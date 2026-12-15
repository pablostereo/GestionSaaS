using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Negocio.Dtos;

// ===================== Comprobantes de proveedor =====================

/// <summary>Línea de IVA. Si no se informa Importe, se calcula BaseImponible × alícuota.</summary>
public record ComprobanteIvaDto(AlicuotaIva Alicuota, decimal BaseImponible, decimal? Importe);

public record ComprobanteTributoDto(TipoTributo Tipo, string? Jurisdiccion, decimal BaseImponible, decimal Alicuota, decimal Importe);

/// <summary>
/// Alta de un comprobante sin compra (servicios, ND, NC, ajustes internos). Para facturar mercadería
/// usar <see cref="FacturaDeCompraDto"/>: el desglose sale de la compra.
/// En los internos (DebitoInterno / CreditoInterno) Letra, PuntoVenta y Numero se ignoran: X-0000-correlativo.
/// </summary>
public record ComprobanteCrearDto(
    int ProveedorId,
    TipoComprobanteProveedor Tipo,
    LetraComprobante Letra,
    int PuntoVenta,
    long Numero,
    DateTime FechaEmision,
    DateTime? FechaContable,
    DateTime? FechaVencimiento,
    decimal NoGravado,
    decimal Exento,
    List<ComprobanteIvaDto>? Alicuotas,
    List<ComprobanteTributoDto>? Tributos,
    int? ConceptoGananciasId,
    string? Observaciones);

/// <summary>
/// Factura de una compra de mercadería. Los importes salen del total de la compra según
/// la condición de IVA del comercio (ver ReglaIvaCompra); las percepciones se suman aparte.
/// </summary>
public record FacturaDeCompraDto(
    LetraComprobante Letra,
    int PuntoVenta,
    long Numero,
    DateTime? FechaEmision,
    DateTime? FechaVencimiento,
    AlicuotaIva? Alicuota,
    List<ComprobanteTributoDto>? Tributos,
    string? Observaciones);

/// <summary>RowVersion en base64, tal como lo devolvió el último GET (control de concurrencia).</summary>
public record AnulacionDto(string Motivo, string? RowVersion);

public record ImputacionDto(
    int Id,
    DateTime Fecha,
    decimal Importe,
    int ComprobanteDebitoId,
    string ComprobanteDebito,
    int? OrdenPagoId,
    int? OrdenPagoNumero,
    int? ComprobanteCreditoId,
    string? ComprobanteCredito);

public record ComprobanteDto(
    int Id,
    int ProveedorId,
    string Proveedor,
    TipoComprobanteProveedor Tipo,
    LetraComprobante Letra,
    int PuntoVenta,
    long Numero,
    string NumeroCompleto,
    int Signo,
    DateTime FechaEmision,
    DateTime FechaContable,
    DateTime? FechaVencimiento,
    decimal NetoGravado,
    decimal NoGravado,
    decimal Exento,
    decimal TotalIva,
    decimal TotalTributos,
    decimal Total,
    decimal Saldo,
    EstadoComprobante Estado,
    int? CompraId,
    int? ConceptoGananciasId,
    string? Observaciones,
    DateTime? FechaAnulacion,
    string? MotivoAnulacion,
    string RowVersion,
    List<ComprobanteIvaDto> Alicuotas,
    List<ComprobanteTributoDto> Tributos,
    List<ImputacionDto> Imputaciones);

// ===================== Imputaciones =====================

/// <summary>Comprobante de débito a cancelar y cuánto.</summary>
public record ImputacionCrearDto(int ComprobanteId, decimal Importe);

/// <summary>Crédito que se aplica: una NC / Crédito interno (ComprobanteId) o el anticipo de una orden anterior (OrdenPagoId).</summary>
public record CreditoAplicadoDto(int? ComprobanteId, int? OrdenPagoId, decimal Importe);

/// <summary>Aplica créditos (NC, créditos internos, anticipos) a comprobantes de débito, sin orden de pago nueva.</summary>
public record AplicarCreditosDto(int ProveedorId, DateTime? Fecha, List<ImputacionCrearDto> Comprobantes, List<CreditoAplicadoDto> Creditos);

// ===================== Cuenta corriente =====================

public record SaldoProveedorDto(
    int ProveedorId,
    string Proveedor,
    string? Cuit,
    bool Activo,
    decimal Deuda,            // Σ saldo de comprobantes de débito
    decimal AFavor,           // Σ saldo de créditos sin aplicar + anticipos
    decimal Saldo,            // Deuda − AFavor (positivo = le debemos)
    decimal Vencido,          // deuda con vencimiento anterior a hoy
    int ComprobantesPendientes,
    DateTime? ProximoVencimiento);

/// <summary>Movimiento de la cuenta corriente. Debito aumenta la deuda; Credito la baja.</summary>
public record MovimientoCuentaCorrienteDto(
    DateTime Fecha,
    string Tipo,
    string Numero,
    int? ComprobanteId,
    int? OrdenPagoId,
    decimal Debito,
    decimal Credito,
    decimal Saldo);

public record AnticipoDto(int OrdenPagoId, int Numero, DateTime Fecha, decimal Total, decimal Saldo);

public record CuentaCorrienteDto(
    int ProveedorId,
    string Proveedor,
    DateTime? Desde,
    DateTime? Hasta,
    decimal SaldoAnterior,
    List<MovimientoCuentaCorrienteDto> Movimientos,
    decimal SaldoFinal,
    List<ComprobanteDto> Pendientes,
    List<AnticipoDto> Anticipos);

// ===================== Órdenes de pago =====================

public record MedioPagoCrearDto(
    MedioPagoProveedor Medio,
    decimal Importe,
    string? Referencia,
    string? Banco,
    string? NumeroCheque,
    DateTime? FechaEmisionCheque,
    DateTime? FechaPagoCheque);

/// <summary>Retención cargada a mano (IVA, IIBB, SUSS). Ganancias se calcula sola.</summary>
public record RetencionManualDto(int ConceptoRetencionId, decimal BaseImponible, decimal Alicuota, decimal Importe);

/// <summary>
/// Orden de pago: comprobantes a cancelar, créditos que se aplican primero (NC / anticipos anteriores),
/// anticipo adicional (pago a cuenta sin comprobante), medios y retenciones manuales.
/// Los medios deben sumar exactamente el neto a pagar (ver Previsualizar).
/// </summary>
public record OrdenPagoCrearDto(
    int ProveedorId,
    DateTime? Fecha,
    List<ImputacionCrearDto>? Comprobantes,
    List<CreditoAplicadoDto>? Creditos,
    decimal Anticipo,
    List<MedioPagoCrearDto>? Medios,
    List<RetencionManualDto>? RetencionesManuales,
    string? Observaciones);

public record RetencionDto(
    int Id,
    int? NumeroCertificado,
    int ConceptoRetencionId,
    ImpuestoRetencion Impuesto,
    string Codigo,
    string Concepto,
    decimal BasePago,
    decimal BaseAcumuladaAnterior,
    decimal RetenidoAnterior,
    decimal MinimoNoSujeto,
    decimal Alicuota,
    decimal PorcentajeExclusion,
    decimal Importe);

public record PrevisualizacionOrdenPagoDto(
    decimal TotalComprobantes,
    decimal TotalCreditosAplicados,
    decimal Anticipo,
    decimal TotalACancelar,       // lo que cancela esta orden: comprobantes − créditos + anticipo
    List<RetencionDto> Retenciones,
    decimal TotalRetenciones,
    decimal NetoAPagar);          // lo que tienen que sumar los medios

public record MedioPagoDto(int Id, MedioPagoProveedor Medio, decimal Importe, string? Referencia, string? Banco,
                           string? NumeroCheque, DateTime? FechaEmisionCheque, DateTime? FechaPagoCheque);

public record OrdenPagoDto(
    int Id,
    int Numero,
    int ProveedorId,
    string Proveedor,
    DateTime Fecha,
    decimal TotalMedios,
    decimal TotalRetenciones,
    decimal Total,
    decimal Saldo,
    bool Anulada,
    DateTime? FechaAnulacion,
    string? MotivoAnulacion,
    string? Observaciones,
    string RowVersion,
    List<MedioPagoDto> Medios,
    List<RetencionDto> Retenciones,
    List<ImputacionDto> Imputaciones);

/// <summary>Datos para imprimir el certificado de retención.</summary>
public record CertificadoRetencionDto(
    int NumeroCertificado,
    bool Anulado,
    DateTime Fecha,
    int OrdenPagoNumero,
    string AgenteRazonSocial,
    string? AgenteCuit,
    string SujetoRazonSocial,
    string? SujetoCuit,
    string? SujetoDomicilio,
    ImpuestoRetencion Impuesto,
    string Codigo,
    string Concepto,
    decimal BasePago,
    decimal BaseAcumuladaAnterior,
    decimal RetenidoAnterior,
    decimal MinimoNoSujeto,
    decimal Alicuota,
    decimal PorcentajeExclusion,
    decimal Importe);

// ===================== Conceptos de retención =====================

/// <summary>CalculoAutomatico = Ganancias (la orden de pago la calcula sola); el resto se carga a mano.</summary>
public record ConceptoRetencionDto(
    int Id,
    ImpuestoRetencion Impuesto,
    string Codigo,
    string Descripcion,
    string Jurisdiccion,
    decimal AlicuotaInscripto,
    decimal AlicuotaNoInscripto,
    decimal MinimoNoSujeto,
    decimal MinimoRetencion,
    bool UsaEscala,
    bool CalculoAutomatico,
    bool Activo);
