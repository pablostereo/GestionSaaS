using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Entidades;

/// <summary>
/// Pago a un proveedor. Lo que cancela (Total) es lo que sale de caja/banco más lo retenido:
///   Total = TotalMedios + TotalRetenciones = Σ Imputaciones + Saldo
/// Saldo &gt; 0 = anticipo, a favor del comercio, imputable a comprobantes futuros.
/// No se borra: se anula (deshace imputaciones y acumulados; los certificados quedan registrados).
/// </summary>
public class OrdenPago : IEntidadCliente, IVersionado
{
    public int Id { get; set; }

    public Guid ClienteId { get; set; }

    /// <summary>Correlativo por cliente.</summary>
    public int Numero { get; set; }

    public int ProveedorId { get; set; }
    public Proveedor Proveedor { get; set; } = null!;

    public DateTime Fecha { get; set; }

    // Totales de cabecera: los calcula SOLO CalcularTotales() a partir de las líneas.

    /// <summary>Σ Medios.Importe: lo que sale de caja o banco.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalMedios { get; set; }

    /// <summary>Σ Retenciones.Importe: lo que se retiene y se deposita al fisco.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalRetenciones { get; set; }

    /// <summary>Parte de Total todavía sin imputar (anticipo). Lo modifican solo las imputaciones.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Saldo { get; set; }

    [MaxLength(500)]
    public string? Observaciones { get; set; }

    // ---------- Anulación ----------
    public DateTime? FechaAnulacion { get; set; }

    [MaxLength(300)]
    public string? MotivoAnulacion { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<OrdenPagoMedio> Medios { get; set; } = new List<OrdenPagoMedio>();
    public ICollection<OrdenPagoRetencion> Retenciones { get; set; } = new List<OrdenPagoRetencion>();
    public ICollection<ImputacionProveedor> Imputaciones { get; set; } = new List<ImputacionProveedor>();

    // ---------- Reglas ----------

    /// <summary>Deuda que cancela la orden.</summary>
    [NotMapped]
    public decimal Total => TotalMedios + TotalRetenciones;

    [NotMapped]
    public bool Anulada => FechaAnulacion is not null;

    /// <summary>
    /// Calcula y agrega las retenciones de Ganancias de esta orden (antes de CalcularTotales).
    /// La base de cada concepto es la parte sin IVA de lo que se paga de cada comprobante; un anticipo
    /// (pago sin comprobante) usa el importe completo, criterio conservador porque todavía no se conoce su IVA.
    /// Deja una fila por concepto aunque el importe sea 0 (registra la base sumada al acumulado mensual).
    /// Actualiza el acumulado mensual de cada concepto. Los números de certificado (solo Importe &gt; 0) los asigna quien llama.
    /// </summary>
    /// <param name="pagos">Comprobante e importe que se le paga; comprobante null = anticipo.</param>
    /// <param name="acumuladoDe">Devuelve (o crea) el acumulado del proveedor para ese concepto y período.</param>
    public List<OrdenPagoRetencion> AplicarRetencionesGanancias(
        IEnumerable<(ComprobanteProveedor? Comprobante, decimal Importe)> pagos,
        Func<ConceptoRetencion, int, AcumuladoRetencionMensual> acumuladoDe,
        int utcOffsetMinutos = Constantes.UtcOffsetMinutosPorDefecto)
    {
        var nuevas = new List<OrdenPagoRetencion>();
        if (!Proveedor.SujetoARetencionGanancias) return nuevas;

        var porConcepto = pagos
            .Select(p => (Concepto: p.Comprobante?.ConceptoGananciasEfectivo(Proveedor) ?? Proveedor.ConceptoGanancias!,
                          Base: p.Comprobante?.BaseGanancias(p.Importe) ?? p.Importe))
            .Where(p => p.Concepto is { Activo: true })
            .GroupBy(p => p.Concepto, p => p.Base);

        var periodo = AcumuladoRetencionMensual.PeriodoDe(Fecha, utcOffsetMinutos);
        var dia = DateOnly.FromDateTime(Fecha.AddMinutes(utcOffsetMinutos));
        var exclusion = Proveedor.Exclusiones
            .Where(x => x.Impuesto == ImpuestoRetencion.Ganancias && x.VigenteEl(dia))
            .Select(x => x.Porcentaje).DefaultIfEmpty(0).Max();

        foreach (var grupo in porConcepto)
        {
            var concepto = grupo.Key;
            var basePago = grupo.Sum();
            var acumulado = acumuladoDe(concepto, periodo);
            var importe = concepto.CalcularGanancias(Proveedor.InscriptoGanancias, basePago,
                acumulado.BaseAcumulada, acumulado.RetenidoAcumulado, exclusion);

            var retencion = new OrdenPagoRetencion
            {
                ClienteId = ClienteId,
                Concepto = concepto,
                BasePago = basePago,
                BaseAcumuladaAnterior = acumulado.BaseAcumulada,
                RetenidoAnterior = acumulado.RetenidoAcumulado,
                MinimoNoSujeto = Proveedor.InscriptoGanancias ? concepto.MinimoNoSujeto : 0,
                Alicuota = concepto.UsaEscala && Proveedor.InscriptoGanancias ? 0
                         : Proveedor.InscriptoGanancias ? concepto.AlicuotaInscripto : concepto.AlicuotaNoInscripto,
                PorcentajeExclusion = exclusion,
                Importe = importe
            };
            Retenciones.Add(retencion);
            nuevas.Add(retencion);

            // Los pagos sin retención también suman al acumulado (cuentan para el mínimo no sujeto)
            acumulado.BaseAcumulada += basePago;
            acumulado.RetenidoAcumulado += importe;
        }

        return nuevas;
    }

    /// <summary>Recalcula los totales desde las líneas. Usar al armar la orden, antes de imputarla: deja Saldo = Total.</summary>
    public void CalcularTotales()
    {
        TotalMedios = Medios.Sum(m => m.Importe);
        TotalRetenciones = Retenciones.Sum(r => r.Importe);
        Saldo = Total;
    }

    /// <summary>
    /// Anula la orden: devuelve los saldos de todas sus imputaciones (también las de su anticipo
    /// aplicado después a otros comprobantes) y la marca anulada. Devuelve las imputaciones que hay que
    /// eliminar. El ajuste del acumulado de Ganancias lo hace quien llama (necesita los acumulados cargados).
    /// Requiere Imputaciones con su ComprobanteDebito cargados.
    /// </summary>
    public List<ImputacionProveedor> Anular(DateTime fechaUtc, string motivo)
    {
        if (Anulada)
            throw new InvalidOperationException("La orden de pago ya está anulada.");

        var revertidas = Imputaciones.ToList();
        foreach (var imputacion in revertidas)
            imputacion.Revertir();

        FechaAnulacion = fechaUtc;
        MotivoAnulacion = motivo;
        return revertidas;
    }

    internal void Descontar(decimal importe)
    {
        if (Anulada)
            throw new InvalidOperationException("La orden de pago está anulada.");
        if (importe <= 0 || importe > Saldo)
            throw new InvalidOperationException($"Importe a imputar inválido: {importe} (saldo {Saldo}).");
        Saldo -= importe;
    }

    internal void Reintegrar(decimal importe)
    {
        if (importe <= 0 || Saldo + importe > Total)
            throw new InvalidOperationException($"Importe a reintegrar inválido: {importe}.");
        Saldo += importe;
    }
}

/// <summary>Medio con que se paga (parte de) una orden de pago. Cheques y eCheq: solo propios.</summary>
public class OrdenPagoMedio
{
    public int Id { get; set; }

    public int OrdenPagoId { get; set; }
    public OrdenPago OrdenPago { get; set; } = null!;

    public MedioPagoProveedor Medio { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Importe { get; set; }

    /// <summary>Transferencia: nº de operación o CBU/alias destino.</summary>
    [MaxLength(100)]
    public string? Referencia { get; set; }

    // ---------- Cheque / eCheq propio ----------
    [MaxLength(100)]
    public string? Banco { get; set; }

    /// <summary>Número del cheque, o ID del eCheq.</summary>
    [MaxLength(30)]
    public string? NumeroCheque { get; set; }

    public DateTime? FechaEmisionCheque { get; set; }

    /// <summary>Fecha de pago (cheque diferido).</summary>
    public DateTime? FechaPagoCheque { get; set; }
}
