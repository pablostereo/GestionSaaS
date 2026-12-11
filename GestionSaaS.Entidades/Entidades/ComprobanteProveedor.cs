using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Entidades;

/// <summary>
/// Comprobante recibido de un proveedor: Factura, ND o Débito interno suman deuda;
/// NC o Crédito interno la restan. NUNCA toca stock: eso lo hace solo <see cref="Compra"/>.
/// Una factura de mercadería se vincula 1 a 1 con su compra (<see cref="CompraId"/>).
/// </summary>
public class ComprobanteProveedor : IEntidadCliente, IVersionado
{
    public int Id { get; set; }

    public Guid ClienteId { get; set; }

    public int ProveedorId { get; set; }
    public Proveedor Proveedor { get; set; } = null!;

    public TipoComprobanteProveedor Tipo { get; set; }
    public LetraComprobante Letra { get; set; }

    /// <summary>Punto de venta del proveedor. 0 en los comprobantes internos.</summary>
    public int PuntoVenta { get; set; }

    /// <summary>Número del proveedor. En los internos, correlativo automático.</summary>
    public long Numero { get; set; }

    public DateTime FechaEmision { get; set; }

    /// <summary>Fecha en que se registra (define el período del libro IVA compras).</summary>
    public DateTime FechaContable { get; set; }

    public DateTime? FechaVencimiento { get; set; }

    // ---------- Importes (siempre positivos: el signo lo da el Tipo) ----------
    // Los totales de cabecera los calcula SOLO CalcularTotales() a partir de las líneas.

    /// <summary>Σ Alicuotas.BaseImponible.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal NetoGravado { get; set; }

    /// <summary>Conceptos no gravados. En comprobantes C (no discriminan IVA) va acá todo el importe.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal NoGravado { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Exento { get; set; }

    /// <summary>Σ Alicuotas.Importe.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalIva { get; set; }

    /// <summary>Σ Tributos.Importe (percepciones, impuestos internos…).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalTributos { get; set; }

    /// <summary>NetoGravado + NoGravado + Exento + TotalIva + TotalTributos.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Total { get; set; }

    /// <summary>Parte del Total todavía sin imputar (0..Total). Lo modifican solo las imputaciones.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Saldo { get; set; }

    // ---------- Vínculos ----------

    /// <summary>Compra (mercadería y stock) que factura este comprobante. Única: una compra se factura una sola vez.</summary>
    public int? CompraId { get; set; }
    public Compra? Compra { get; set; }

    /// <summary>Concepto de Ganancias de este comprobante, si es distinto del habitual del proveedor (ej. un flete).</summary>
    public int? ConceptoGananciasId { get; set; }
    public ConceptoRetencion? ConceptoGanancias { get; set; }

    [MaxLength(500)]
    public string? Observaciones { get; set; }

    // ---------- Anulación (no se borra: queda registrado) ----------
    public DateTime? FechaAnulacion { get; set; }

    [MaxLength(300)]
    public string? MotivoAnulacion { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<ComprobanteProveedorIva> Alicuotas { get; set; } = new List<ComprobanteProveedorIva>();
    public ICollection<ComprobanteProveedorTributo> Tributos { get; set; } = new List<ComprobanteProveedorTributo>();

    /// <summary>Imputaciones que cancelan este comprobante (si es de débito).</summary>
    public ICollection<ImputacionProveedor> ImputacionesRecibidas { get; set; } = new List<ImputacionProveedor>();

    /// <summary>Imputaciones donde este comprobante es el crédito aplicado (NC / Crédito interno).</summary>
    public ICollection<ImputacionProveedor> ImputacionesAplicadas { get; set; } = new List<ImputacionProveedor>();

    // ---------- Reglas (definidas una sola vez) ----------

    [NotMapped]
    public EstadoComprobante Estado =>
        FechaAnulacion is not null ? EstadoComprobante.Anulado
        : Saldo == 0 ? EstadoComprobante.Cancelado
        : Saldo < Total ? EstadoComprobante.Parcial
        : EstadoComprobante.Pendiente;

    /// <summary>Número para mostrar: "A-0003-00012841".</summary>
    [NotMapped]
    public string NumeroCompleto => $"{Letra}-{PuntoVenta:D4}-{Numero:D8}";

    /// <summary>
    /// Anula el comprobante. Solo si no tiene imputaciones (Saldo == Total): primero hay que anular
    /// las órdenes de pago o desaplicar los créditos que lo afectan. Libera la compra vinculada
    /// para que se pueda cargar la factura correcta.
    /// </summary>
    public void Anular(DateTime fechaUtc, string motivo)
    {
        if (FechaAnulacion is not null)
            throw new InvalidOperationException("El comprobante ya está anulado.");
        if (Saldo != Total)
            throw new InvalidOperationException("El comprobante tiene imputaciones.");

        if (CompraId is not null || Compra is not null)
        {
            Observaciones = $"{Observaciones} [Anulado: facturaba la compra #{CompraId ?? Compra!.Id}]".Trim();
            CompraId = null;
            Compra = null;
        }
        FechaAnulacion = fechaUtc;
        MotivoAnulacion = motivo;
    }

    /// <summary>Total con signo: positivo = deuda con el proveedor, negativo = crédito a favor.</summary>
    [NotMapped]
    public decimal TotalConSigno => Total * Tipo.Signo();

    /// <summary>
    /// Concepto de Ganancias que se usa al pagar este comprobante: el propio o, si no tiene, el del proveedor.
    /// Requiere las navegaciones ConceptoGanancias cargadas (Include) cuando hay Id.
    /// </summary>
    public ConceptoRetencion? ConceptoGananciasEfectivo(Proveedor proveedor)
    {
        if (ConceptoGanancias is not null) return ConceptoGanancias;
        if (ConceptoGananciasId is not null) throw new InvalidOperationException("Falta cargar ConceptoGanancias del comprobante.");
        if (proveedor.ConceptoGanancias is not null) return proveedor.ConceptoGanancias;
        if (proveedor.ConceptoGananciasId is not null) throw new InvalidOperationException("Falta cargar ConceptoGanancias del proveedor.");
        return null;
    }

    /// <summary>
    /// Recalcula los totales de cabecera desde las líneas de IVA y tributos.
    /// Usar al crear o editar el comprobante (antes de imputarlo): deja Saldo = Total.
    /// </summary>
    public void CalcularTotales()
    {
        NetoGravado = Alicuotas.Sum(a => a.BaseImponible);
        TotalIva = Alicuotas.Sum(a => a.Importe);
        TotalTributos = Tributos.Sum(t => t.Importe);
        Total = NetoGravado + NoGravado + Exento + TotalIva + TotalTributos;
        Saldo = Total;
    }

    /// <summary>
    /// Base de la retención de Ganancias para un pago de <paramref name="importe"/>:
    /// la parte proporcional sin IVA ni percepciones (prorrata de Neto + No gravado + Exento sobre el Total).
    /// </summary>
    public decimal BaseGanancias(decimal importe) =>
        Total == 0 ? 0 : Math.Round(importe * (NetoGravado + NoGravado + Exento) / Total, 2);

    /// <summary>Baja el saldo pendiente. Lo usan solo las imputaciones (ver <see cref="ImputacionProveedor"/>).</summary>
    internal void Descontar(decimal importe)
    {
        if (FechaAnulacion is not null)
            throw new InvalidOperationException("El comprobante está anulado.");
        if (importe <= 0 || importe > Saldo)
            throw new InvalidOperationException($"Importe a imputar inválido: {importe} (saldo {Saldo}).");
        Saldo -= importe;
    }

    /// <summary>Devuelve saldo al deshacer una imputación (anulación de una orden de pago).</summary>
    internal void Reintegrar(decimal importe)
    {
        if (importe <= 0 || Saldo + importe > Total)
            throw new InvalidOperationException($"Importe a reintegrar inválido: {importe}.");
        Saldo += importe;
    }
}

/// <summary>Desglose de IVA del comprobante: una línea por alícuota.</summary>
public class ComprobanteProveedorIva
{
    public int Id { get; set; }

    public int ComprobanteProveedorId { get; set; }
    public ComprobanteProveedor Comprobante { get; set; } = null!;

    public AlicuotaIva Alicuota { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal BaseImponible { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Importe { get; set; }
}

/// <summary>Percepción o impuesto incluido en el comprobante (percepción de IVA, de IIBB, impuestos internos…).</summary>
public class ComprobanteProveedorTributo
{
    public int Id { get; set; }

    public int ComprobanteProveedorId { get; set; }
    public ComprobanteProveedor Comprobante { get; set; } = null!;

    public TipoTributo Tipo { get; set; }

    /// <summary>Provincia (percepciones de IIBB).</summary>
    [MaxLength(50)]
    public string? Jurisdiccion { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal BaseImponible { get; set; }

    /// <summary>Porcentaje informado en el comprobante (informativo).</summary>
    [Column(TypeName = "decimal(9,4)")]
    public decimal Alicuota { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Importe { get; set; }
}
