using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Entidades;

/// <summary>
/// Concepto de retención configurable por cliente (régimen, alícuotas y mínimos).
/// Se precarga al dar de alta el comercio (ver <see cref="Datos.ConceptosRetencionIniciales"/>).
/// Solo Ganancias se calcula automáticamente; el resto se carga a mano en la orden de pago.
/// </summary>
public class ConceptoRetencion : IEntidadCliente
{
    public int Id { get; set; }

    public Guid ClienteId { get; set; }

    public ImpuestoRetencion Impuesto { get; set; }

    /// <summary>Código de régimen (RG 830: 78 bienes muebles, 94 locaciones y servicios…).</summary>
    [Required, MaxLength(10)]
    public string Codigo { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Descripcion { get; set; } = string.Empty;

    /// <summary>Provincia (IIBB). Vacío ("") en los impuestos nacionales: así entra en el índice único.</summary>
    [Required, MaxLength(50)]
    public string Jurisdiccion { get; set; } = string.Empty;

    /// <summary>Porcentaje para proveedores inscriptos (ej. 2 = 2%). Ignorado si UsaEscala.</summary>
    [Column(TypeName = "decimal(9,4)")]
    public decimal AlicuotaInscripto { get; set; }

    /// <summary>Porcentaje para proveedores no inscriptos.</summary>
    [Column(TypeName = "decimal(9,4)")]
    public decimal AlicuotaNoInscripto { get; set; }

    /// <summary>Mínimo no sujeto mensual por proveedor (solo inscriptos).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MinimoNoSujeto { get; set; }

    /// <summary>Si la retención calculada no llega a este importe, no se retiene.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MinimoRetencion { get; set; }

    /// <summary>Inscriptos: se aplica la escala (honorarios, etc.) en lugar de AlicuotaInscripto.</summary>
    public bool UsaEscala { get; set; }

    public bool Activo { get; set; } = true;

    public ICollection<EscalaRetencion> Escala { get; set; } = new List<EscalaRetencion>();

    /// <summary>Solo Ganancias se calcula sola en esta etapa.</summary>
    [NotMapped]
    public bool CalculoAutomatico => Impuesto == ImpuestoRetencion.Ganancias;

    /// <summary>
    /// Retención de Ganancias (RG 830) para un pago, acumulando lo pagado y retenido en el mes
    /// al mismo proveedor por este concepto. Único lugar donde está la fórmula.
    /// </summary>
    /// <param name="inscripto">Proveedor inscripto en Ganancias.</param>
    /// <param name="basePago">Base de este pago (neta de IVA).</param>
    /// <param name="baseAnterior">Base ya pagada en el mes (acumulado), antes de este pago.</param>
    /// <param name="retenidoAnterior">Ya retenido en el mes, antes de este pago.</param>
    /// <param name="porcentajeExclusion">0..100 según el certificado de exclusión vigente.</param>
    public decimal CalcularGanancias(bool inscripto, decimal basePago, decimal baseAnterior,
                                     decimal retenidoAnterior, decimal porcentajeExclusion)
    {
        if (basePago <= 0) return 0;

        decimal retencion;
        if (inscripto)
        {
            // Sobre el acumulado del mes menos el mínimo no sujeto, descontando lo ya retenido
            var sujeto = baseAnterior + basePago - MinimoNoSujeto;
            if (sujeto <= 0) return 0;
            var bruto = UsaEscala ? AplicarEscala(sujeto) : sujeto * AlicuotaInscripto / 100;
            retencion = bruto * (1 - porcentajeExclusion / 100) - retenidoAnterior;
        }
        else
        {
            // No inscriptos: sobre cada pago, sin mínimo no sujeto
            retencion = basePago * AlicuotaNoInscripto / 100 * (1 - porcentajeExclusion / 100);
        }

        retencion = Math.Round(retencion, 2);
        return retencion < MinimoRetencion || retencion <= 0 ? 0 : retencion;
    }

    private decimal AplicarEscala(decimal importe)
    {
        var tramo = Escala.OrderBy(t => t.Desde).LastOrDefault(t => importe > t.Desde)
            ?? throw new InvalidOperationException($"El concepto {Codigo} usa escala pero no tiene tramos.");
        return tramo.ImporteFijo + (importe - tramo.Desde) * tramo.Porcentaje / 100;
    }
}

/// <summary>Tramo de escala para conceptos que la usan: ImporteFijo + (importe − Desde) × Porcentaje.</summary>
public class EscalaRetencion
{
    public int Id { get; set; }

    public int ConceptoRetencionId { get; set; }
    public ConceptoRetencion Concepto { get; set; } = null!;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Desde { get; set; }

    /// <summary>null = sin tope (último tramo). Informativo: el tramo se elige por Desde.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? Hasta { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal ImporteFijo { get; set; }

    /// <summary>Porcentaje sobre el excedente de Desde.</summary>
    [Column(TypeName = "decimal(9,4)")]
    public decimal Porcentaje { get; set; }
}

/// <summary>Certificado de exclusión (total o parcial) presentado por un proveedor.</summary>
public class ExclusionRetencion : IEntidadCliente
{
    public int Id { get; set; }

    public Guid ClienteId { get; set; }

    public int ProveedorId { get; set; }
    public Proveedor Proveedor { get; set; } = null!;

    public ImpuestoRetencion Impuesto { get; set; }

    /// <summary>0..100. 100 = exclusión total.</summary>
    [Column(TypeName = "decimal(9,4)")]
    public decimal Porcentaje { get; set; }

    public DateOnly VigenciaDesde { get; set; }
    public DateOnly VigenciaHasta { get; set; }

    [MaxLength(50)]
    public string? NumeroCertificado { get; set; }

    public bool VigenteEl(DateOnly fecha) => fecha >= VigenciaDesde && fecha <= VigenciaHasta;
}

/// <summary>
/// Retención practicada en una orden de pago. Guarda una "foto" de los parámetros del cálculo
/// para reimprimir el certificado igual aunque después cambie la configuración del concepto.
/// Ganancias deja una fila por concepto aunque no corresponda retener (Importe 0, sin certificado):
/// es la base que la orden sumó al acumulado mensual, y la que se descuenta si se anula.
/// Tiene ClienteId propio porque el número de certificado es único por cliente.
/// </summary>
public class OrdenPagoRetencion : IEntidadCliente
{
    public int Id { get; set; }

    public Guid ClienteId { get; set; }

    public int OrdenPagoId { get; set; }
    public OrdenPago OrdenPago { get; set; } = null!;

    public int ConceptoRetencionId { get; set; }
    public ConceptoRetencion Concepto { get; set; } = null!;

    /// <summary>Correlativo por cliente. null cuando no hubo retención (Importe 0).</summary>
    public int? NumeroCertificado { get; set; }

    // ---------- Foto del cálculo ----------

    /// <summary>Base de este pago para el concepto (neta de IVA).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal BasePago { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal BaseAcumuladaAnterior { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal RetenidoAnterior { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal MinimoNoSujeto { get; set; }

    /// <summary>Porcentaje aplicado (0 si el concepto usa escala).</summary>
    [Column(TypeName = "decimal(9,4)")]
    public decimal Alicuota { get; set; }

    [Column(TypeName = "decimal(9,4)")]
    public decimal PorcentajeExclusion { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Importe { get; set; }
}

/// <summary>
/// Acumulado mensual por proveedor y concepto: lo pagado (base) y lo retenido en el mes,
/// para aplicar el mínimo no sujeto de Ganancias. Incluye los pagos que no tuvieron retención.
/// Es una caché reconstruible desde las órdenes de pago no anuladas del mes; su RowVersion
/// impide que dos órdenes simultáneas al mismo proveedor calculen sobre el mismo acumulado.
/// </summary>
public class AcumuladoRetencionMensual : IEntidadCliente, IVersionado
{
    public int Id { get; set; }

    public Guid ClienteId { get; set; }

    public int ProveedorId { get; set; }
    public Proveedor Proveedor { get; set; } = null!;

    public int ConceptoRetencionId { get; set; }
    public ConceptoRetencion Concepto { get; set; } = null!;

    /// <summary>AAAAMM, en hora local del comercio (ver <see cref="PeriodoDe"/>).</summary>
    public int Periodo { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal BaseAcumulada { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal RetenidoAcumulado { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    /// <summary>Período AAAAMM de una fecha UTC, según la hora local del comercio.</summary>
    public static int PeriodoDe(DateTime fechaUtc, int utcOffsetMinutos = Constantes.UtcOffsetMinutosPorDefecto)
    {
        var local = fechaUtc.AddMinutes(utcOffsetMinutos);
        return local.Year * 100 + local.Month;
    }
}
