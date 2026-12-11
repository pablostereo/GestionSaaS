using GestionSaaS.Entidades;
using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Negocio.CuentaCorriente;

/// <summary>
/// Regla única de IVA en compras de mercadería, según la condición del comercio:
/// - Responsable Inscripto + factura A/M: el IVA es crédito fiscal → el costo es NETO.
///   El costo cargado en la compra es sin IVA y la factura suma el IVA encima.
/// - Cualquier otro caso (Monotributo, Exento, o facturas B/C): el IVA es costo → el costo INCLUYE IVA.
///   El costo cargado en la compra es el final y la factura lo desglosa hacia adentro.
/// El stock y el costo de los productos no cambian: Compra sigue igual; la regla define cómo se arma la factura.
/// </summary>
public static class ReglaIvaCompra
{
    /// <summary>true si el comercio puede computar el IVA de esta factura como crédito fiscal.</summary>
    public static bool IvaComputable(CondicionIva comercio, LetraComprobante letra) =>
        comercio == CondicionIva.ResponsableInscripto && letra is LetraComprobante.A or LetraComprobante.M;

    /// <summary>true si el costo de la mercadería incluye el IVA (para mostrar en la carga de compras).</summary>
    public static bool CostoIncluyeIva(CondicionIva comercio) => comercio != CondicionIva.ResponsableInscripto;

    /// <summary>Parte de la factura que es costo de mercadería (sin percepciones).</summary>
    public static decimal ImporteCosto(ComprobanteProveedor factura, CondicionIva comercio) =>
        factura.NetoGravado + factura.NoGravado + factura.Exento
        + (IvaComputable(comercio, factura.Letra) ? 0 : factura.TotalIva);

    /// <summary>
    /// Completa los importes de la factura a partir del total de la compra y llama a CalcularTotales.
    /// A/M discriminan IVA; B/C no (todo el importe va como no gravado). Los tributos ya deben estar cargados.
    /// </summary>
    public static void Desglosar(ComprobanteProveedor factura, decimal montoCompra, CondicionIva comercio, AlicuotaIva alicuota)
    {
        factura.Alicuotas.Clear();
        factura.NoGravado = 0;
        factura.Exento = 0;

        if (factura.Letra is LetraComprobante.A or LetraComprobante.M)
        {
            var porcentaje = alicuota.Porcentaje() / 100;
            decimal neto, iva;
            if (IvaComputable(comercio, factura.Letra))
            {
                neto = montoCompra;                                     // costo cargado sin IVA
                iva = Math.Round(neto * porcentaje, 2);
            }
            else
            {
                neto = Math.Round(montoCompra / (1 + porcentaje), 2);   // costo cargado con IVA
                iva = montoCompra - neto;
            }
            factura.Alicuotas.Add(new ComprobanteProveedorIva { Alicuota = alicuota, BaseImponible = neto, Importe = iva });
        }
        else
            factura.NoGravado = montoCompra;

        factura.CalcularTotales();
    }
}
