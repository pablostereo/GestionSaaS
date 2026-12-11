using GestionSaaS.Entidades.Enums;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Entidades.Datos;

/// <summary>
/// Conceptos de retención con que arranca cada comercio. Después cada uno los edita
/// (los montos de AFIP se actualizan seguido: revisar contra la RG vigente).
/// </summary>
public static class ConceptosRetencionIniciales
{
    public const string CodigoBienesMuebles = "78";
    public const string CodigoServicios = "94";

    public static List<ConceptoRetencion> Crear(Guid clienteId) =>
    [
        // ----- Ganancias (RG 830): cálculo automático -----
        new() { ClienteId = clienteId, Impuesto = ImpuestoRetencion.Ganancias, Codigo = CodigoBienesMuebles,
                Descripcion = "Enajenación de bienes muebles y bienes de cambio",
                AlicuotaInscripto = 2, AlicuotaNoInscripto = 10, MinimoNoSujeto = 224_000, MinimoRetencion = 240 },
        new() { ClienteId = clienteId, Impuesto = ImpuestoRetencion.Ganancias, Codigo = CodigoServicios,
                Descripcion = "Locaciones de obra y/o servicios",
                AlicuotaInscripto = 2, AlicuotaNoInscripto = 28, MinimoNoSujeto = 67_170, MinimoRetencion = 240 },
        new() { ClienteId = clienteId, Impuesto = ImpuestoRetencion.Ganancias, Codigo = "31",
                Descripcion = "Alquileres de inmuebles urbanos",
                AlicuotaInscripto = 6, AlicuotaNoInscripto = 28, MinimoNoSujeto = 11_200, MinimoRetencion = 240 },
        new() { ClienteId = clienteId, Impuesto = ImpuestoRetencion.Ganancias, Codigo = "116",
                Descripcion = "Honorarios profesionales (escala)", UsaEscala = true,
                AlicuotaNoInscripto = 28, MinimoNoSujeto = 160_000, MinimoRetencion = 240,
                Escala =
                [
                    new() { Desde = 0,      Hasta = 8_000,  ImporteFijo = 0,      Porcentaje = 5 },
                    new() { Desde = 8_000,  Hasta = 16_000, ImporteFijo = 400,    Porcentaje = 9 },
                    new() { Desde = 16_000, Hasta = 24_000, ImporteFijo = 1_120,  Porcentaje = 12 },
                    new() { Desde = 24_000, Hasta = 32_000, ImporteFijo = 2_080,  Porcentaje = 15 },
                    new() { Desde = 32_000, Hasta = 48_000, ImporteFijo = 3_280,  Porcentaje = 19 },
                    new() { Desde = 48_000, Hasta = 64_000, ImporteFijo = 6_320,  Porcentaje = 23 },
                    new() { Desde = 64_000, Hasta = 96_000, ImporteFijo = 10_000, Porcentaje = 27 },
                    new() { Desde = 96_000, Hasta = null,   ImporteFijo = 18_640, Porcentaje = 31 }
                ] },

        // ----- Resto: se registran a mano en la orden de pago -----
        new() { ClienteId = clienteId, Impuesto = ImpuestoRetencion.Iva, Codigo = "IVA",
                Descripcion = "Retención de IVA (carga manual)" },
        new() { ClienteId = clienteId, Impuesto = ImpuestoRetencion.IngresosBrutos, Codigo = "IIBB", Jurisdiccion = "Buenos Aires",
                Descripcion = "Retención de Ingresos Brutos (carga manual)" },
        new() { ClienteId = clienteId, Impuesto = ImpuestoRetencion.Suss, Codigo = "SUSS",
                Descripcion = "Retención SUSS (carga manual)" }
    ];

    /// <summary>Agrega los conceptos a los comercios que todavía no tienen ninguno (bases existentes).</summary>
    public static async Task CompletarAsync(AppDbContext db)
    {
        var conConceptos = db.ConceptosRetencion.IgnoreQueryFilters().Select(c => c.ClienteId);
        var sinConceptos = await db.Clientes.Where(c => !conConceptos.Contains(c.Id)).Select(c => c.Id).ToListAsync();
        if (sinConceptos.Count == 0) return;

        foreach (var id in sinConceptos)
            db.ConceptosRetencion.AddRange(Crear(id));
        await db.SaveChangesAsync();
    }
}
