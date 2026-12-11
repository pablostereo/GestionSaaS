namespace GestionSaaS.Entidades.Enums;

// Enums del módulo Cuenta Corriente de Proveedores, Órdenes de Pago y Retenciones.

/// <summary>Condición frente al IVA (del comercio y de sus proveedores).</summary>
public enum CondicionIva
{
    ResponsableInscripto = 1,
    Monotributo = 2,
    Exento = 3,
    NoAlcanzado = 4,
    ConsumidorFinal = 5
}

/// <summary>
/// Comprobante recibido de un proveedor. Los de débito suman deuda; los de crédito la restan.
/// El signo NO se guarda en la base: se deriva del tipo con <see cref="TipoComprobanteProveedorExtensiones.Signo"/>.
/// </summary>
public enum TipoComprobanteProveedor
{
    Factura = 1,
    NotaDebito = 2,
    NotaCredito = 3,
    /// <summary>Ajuste interno no fiscal (saldo inicial, diferencias). Letra X.</summary>
    DebitoInterno = 4,
    /// <summary>Ajuste interno no fiscal a favor del comercio. Letra X.</summary>
    CreditoInterno = 5
}

public static class TipoComprobanteProveedorExtensiones
{
    /// <summary>true si el comprobante aumenta la deuda con el proveedor.</summary>
    public static bool EsDebito(this TipoComprobanteProveedor tipo) =>
        tipo is TipoComprobanteProveedor.Factura or TipoComprobanteProveedor.NotaDebito or TipoComprobanteProveedor.DebitoInterno;

    /// <summary>+1 si suma deuda, -1 si la resta.</summary>
    public static int Signo(this TipoComprobanteProveedor tipo) => tipo.EsDebito() ? 1 : -1;

    /// <summary>Ajustes internos: no son fiscales (no van al libro IVA) y se numeran solos.</summary>
    public static bool EsInterno(this TipoComprobanteProveedor tipo) =>
        tipo is TipoComprobanteProveedor.DebitoInterno or TipoComprobanteProveedor.CreditoInterno;
}

/// <summary>Letra del comprobante. X = comprobante interno, no fiscal.</summary>
public enum LetraComprobante
{
    A = 1,
    B = 2,
    C = 3,
    M = 4,
    X = 5
}

/// <summary>
/// Estado de un comprobante. No se guarda: se calcula a partir de Saldo y FechaAnulacion
/// (ver <see cref="ComprobanteProveedor.Estado"/>).
/// </summary>
public enum EstadoComprobante
{
    Pendiente = 1,
    Parcial = 2,
    Cancelado = 3,
    Anulado = 4
}

/// <summary>Alícuotas de IVA. Los valores son los códigos de AFIP (libro IVA / factura electrónica).</summary>
public enum AlicuotaIva
{
    Cero = 3,
    DiezComaCinco = 4,
    Veintiuno = 5,
    Veintisiete = 6,
    Cinco = 8,
    DosComaCinco = 9
}

public static class AlicuotaIvaExtensiones
{
    public static decimal Porcentaje(this AlicuotaIva alicuota) => alicuota switch
    {
        AlicuotaIva.Cero => 0m,
        AlicuotaIva.DiezComaCinco => 10.5m,
        AlicuotaIva.Veintiuno => 21m,
        AlicuotaIva.Veintisiete => 27m,
        AlicuotaIva.Cinco => 5m,
        AlicuotaIva.DosComaCinco => 2.5m,
        _ => throw new ArgumentOutOfRangeException(nameof(alicuota))
    };
}

/// <summary>Percepciones e impuestos que vienen incluidos en el comprobante del proveedor.</summary>
public enum TipoTributo
{
    PercepcionIva = 1,
    PercepcionIngresosBrutos = 2,
    PercepcionGanancias = 3,
    ImpuestoInterno = 4,
    ImpuestoMunicipal = 5,
    Otro = 99
}

/// <summary>
/// Cómo se paga a un proveedor. Es distinto de <see cref="MedioPago"/>, que es el de las ventas
/// (tarjetas, MercadoPago, cuenta corriente del cliente).
/// </summary>
public enum MedioPagoProveedor
{
    Efectivo = 1,
    Transferencia = 2,
    /// <summary>Cheque propio en papel.</summary>
    Cheque = 3,
    /// <summary>Cheque electrónico propio.</summary>
    ECheq = 4
}

/// <summary>Impuesto al que corresponde una retención.</summary>
public enum ImpuestoRetencion
{
    /// <summary>RG 830. Única con cálculo automático en esta etapa.</summary>
    Ganancias = 1,
    Iva = 2,
    IngresosBrutos = 3,
    Suss = 4
}
