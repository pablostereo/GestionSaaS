using System.ComponentModel.DataAnnotations;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Entidades;

/// <summary>Proveedor de mercadería de un cliente.</summary>
public class Proveedor : IEntidadCliente
{
    public int Id { get; set; }

    public Guid ClienteId { get; set; }
    public Cliente Cliente { get; set; } = null!;

    [Required, MaxLength(150)]
    public string Nombre { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? Cuit { get; set; }

    [MaxLength(50)]
    public string? Telefono { get; set; }

    [MaxLength(256)]
    public string? Email { get; set; }

    // No se borran (tienen compras asociadas): se desactivan
    public bool Activo { get; set; } = true;

    // ---------- Datos fiscales (cuenta corriente y retenciones) ----------

    /// <summary>Razón social para comprobantes y certificados. Si está vacía se usa Nombre.</summary>
    [MaxLength(200)]
    public string? RazonSocial { get; set; }

    [MaxLength(300)]
    public string? Domicilio { get; set; }

    public CondicionIva CondicionIva { get; set; } = CondicionIva.ResponsableInscripto;

    /// <summary>Inscripto en Ganancias: define alícuota y mínimo no sujeto (RG 830).</summary>
    public bool InscriptoGanancias { get; set; } = true;

    /// <summary>Concepto de Ganancias habitual (ej. "Bienes muebles"). null = no se le retiene Ganancias.</summary>
    public int? ConceptoGananciasId { get; set; }
    public ConceptoRetencion? ConceptoGanancias { get; set; }

    public ICollection<Compra> Compras { get; set; } = new List<Compra>();
    public ICollection<ComprobanteProveedor> Comprobantes { get; set; } = new List<ComprobanteProveedor>();
    public ICollection<OrdenPago> OrdenesPago { get; set; } = new List<OrdenPago>();
    public ICollection<ExclusionRetencion> Exclusiones { get; set; } = new List<ExclusionRetencion>();

    /// <summary>
    /// Si corresponde retenerle Ganancias: tiene concepto asignado y no es monotributista
    /// (a los monotributistas no se les retiene por RG 830).
    /// </summary>
    public bool SujetoARetencionGanancias =>
        (ConceptoGananciasId is not null || ConceptoGanancias is not null) && CondicionIva != CondicionIva.Monotributo;
}
