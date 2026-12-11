using System.ComponentModel.DataAnnotations.Schema;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Entidades;

/// <summary>
/// Cancela (total o parcialmente) un comprobante de DÉBITO con un crédito:
/// una orden de pago, o un comprobante de crédito (NC / Crédito interno). Exactamente uno de los dos.
/// Es el único lugar donde cambian los saldos: se crea con <see cref="ConOrdenPago"/> o
/// <see cref="ConComprobanteCredito"/>, y se deshace con <see cref="Revertir"/>.
/// </summary>
public class ImputacionProveedor : IEntidadCliente
{
    public int Id { get; set; }

    public Guid ClienteId { get; set; }

    public DateTime Fecha { get; set; }

    /// <summary>Factura, ND o Débito interno que se cancela.</summary>
    public int ComprobanteDebitoId { get; set; }
    public ComprobanteProveedor ComprobanteDebito { get; set; } = null!;

    /// <summary>Crédito = un pago…</summary>
    public int? OrdenPagoId { get; set; }
    public OrdenPago? OrdenPago { get; set; }

    /// <summary>…o crédito = una NC / Crédito interno.</summary>
    public int? ComprobanteCreditoId { get; set; }
    public ComprobanteProveedor? ComprobanteCredito { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Importe { get; set; }

    /// <summary>Imputa parte de una orden de pago (o de su anticipo) a un comprobante de débito.</summary>
    public static ImputacionProveedor ConOrdenPago(OrdenPago orden, ComprobanteProveedor debito, decimal importe, DateTime fecha)
    {
        ValidarDebito(debito, orden.ProveedorId, orden.Proveedor, orden.ClienteId);
        debito.Descontar(importe);
        orden.Descontar(importe);

        var imputacion = new ImputacionProveedor
        {
            ClienteId = orden.ClienteId, Fecha = fecha, ComprobanteDebito = debito, OrdenPago = orden, Importe = importe
        };
        orden.Imputaciones.Add(imputacion);
        return imputacion;
    }

    /// <summary>Aplica una NC / Crédito interno a un comprobante de débito del mismo proveedor.</summary>
    public static ImputacionProveedor ConComprobanteCredito(ComprobanteProveedor credito, ComprobanteProveedor debito, decimal importe, DateTime fecha)
    {
        if (credito.Tipo.EsDebito())
            throw new InvalidOperationException("Solo se puede aplicar una nota de crédito o un crédito interno.");
        ValidarDebito(debito, credito.ProveedorId, credito.Proveedor, credito.ClienteId);
        debito.Descontar(importe);
        credito.Descontar(importe);

        var imputacion = new ImputacionProveedor
        {
            ClienteId = credito.ClienteId, Fecha = fecha, ComprobanteDebito = debito, ComprobanteCredito = credito, Importe = importe
        };
        credito.ImputacionesAplicadas.Add(imputacion);
        return imputacion;
    }

    /// <summary>Devuelve los saldos a los dos lados (la imputación después se elimina).</summary>
    public void Revertir()
    {
        if (OrdenPago is null && ComprobanteCredito is null)
            throw new InvalidOperationException("Para revertir hay que cargar la orden de pago o el comprobante de crédito.");
        ComprobanteDebito.Reintegrar(Importe);
        if (OrdenPago is not null) OrdenPago.Reintegrar(Importe);
        else ComprobanteCredito!.Reintegrar(Importe);
    }

    private static void ValidarDebito(ComprobanteProveedor debito, int proveedorId, Proveedor? proveedor, Guid clienteId)
    {
        if (!debito.Tipo.EsDebito())
            throw new InvalidOperationException("Solo se imputan comprobantes de débito (factura, ND, débito interno).");

        // Compara por navegación si está cargada (entidades nuevas todavía tienen Id 0), si no por Id
        var mismoProveedor = proveedor is not null && debito.Proveedor is not null
            ? ReferenceEquals(proveedor, debito.Proveedor) || (proveedor.Id != 0 && proveedor.Id == debito.Proveedor.Id)
            : proveedorId == debito.ProveedorId;
        if (!mismoProveedor)
            throw new InvalidOperationException("El comprobante es de otro proveedor.");
        if (debito.ClienteId != clienteId)
            throw new InvalidOperationException("El comprobante es de otro cliente.");
    }
}
