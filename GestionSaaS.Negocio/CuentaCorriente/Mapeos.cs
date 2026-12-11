using GestionSaaS.Entidades;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.Dtos;

namespace GestionSaaS.Negocio.CuentaCorriente;

/// <summary>Entidad → DTO del módulo de cuenta corriente (un solo lugar para cada conversión).</summary>
internal static class Mapeos
{
    public static string Version(byte[] rowVersion) => Convert.ToBase64String(rowVersion);

    public static ComprobanteDto ADto(this ComprobanteProveedor c) => new(
        c.Id, c.ProveedorId, c.Proveedor?.Nombre ?? "", c.Tipo, c.Letra, c.PuntoVenta, c.Numero, c.NumeroCompleto,
        c.Tipo.Signo(), c.FechaEmision, c.FechaContable, c.FechaVencimiento,
        c.NetoGravado, c.NoGravado, c.Exento, c.TotalIva, c.TotalTributos, c.Total, c.Saldo, c.Estado,
        c.CompraId, c.ConceptoGananciasId, c.Observaciones, c.FechaAnulacion, c.MotivoAnulacion, Version(c.RowVersion),
        c.Alicuotas.Select(a => new ComprobanteIvaDto(a.Alicuota, a.BaseImponible, a.Importe)).ToList(),
        c.Tributos.Select(t => new ComprobanteTributoDto(t.Tipo, t.Jurisdiccion, t.BaseImponible, t.Alicuota, t.Importe)).ToList(),
        c.ImputacionesRecibidas.Concat(c.ImputacionesAplicadas).OrderBy(i => i.Fecha).Select(ADto).ToList());

    public static ImputacionDto ADto(this ImputacionProveedor i) => new(
        i.Id, i.Fecha, i.Importe,
        i.ComprobanteDebitoId, i.ComprobanteDebito?.NumeroCompleto ?? "",
        i.OrdenPagoId, i.OrdenPago?.Numero,
        i.ComprobanteCreditoId, i.ComprobanteCredito?.NumeroCompleto);

    public static RetencionDto ADto(this OrdenPagoRetencion r) => new(
        r.Id, r.NumeroCertificado, r.ConceptoRetencionId, r.Concepto.Impuesto, r.Concepto.Codigo, r.Concepto.Descripcion,
        r.BasePago, r.BaseAcumuladaAnterior, r.RetenidoAnterior, r.MinimoNoSujeto, r.Alicuota, r.PorcentajeExclusion, r.Importe);

    public static OrdenPagoDto ADto(this OrdenPago o) => new(
        o.Id, o.Numero, o.ProveedorId, o.Proveedor?.Nombre ?? "", o.Fecha,
        o.TotalMedios, o.TotalRetenciones, o.Total, o.Saldo, o.Anulada, o.FechaAnulacion, o.MotivoAnulacion,
        o.Observaciones, Version(o.RowVersion),
        o.Medios.Select(m => new MedioPagoDto(m.Id, m.Medio, m.Importe, m.Referencia, m.Banco, m.NumeroCheque,
                                              m.FechaEmisionCheque, m.FechaPagoCheque)).ToList(),
        o.Retenciones.OrderBy(r => r.Concepto.Impuesto).Select(ADto).ToList(),
        o.Imputaciones.OrderBy(i => i.Fecha).Select(ADto).ToList());
}
