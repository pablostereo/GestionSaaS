using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Datos;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Servicios;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Negocio.CuentaCorriente;

/// <summary>
/// Conceptos de retención del comercio (solo lectura). Se usan para elegir el concepto de Ganancias
/// de un proveedor o comprobante y los conceptos de las retenciones manuales (IVA, IIBB, SUSS).
/// </summary>
public class ConceptoRetencionServicio(AppDbContext db, IClienteActual clienteActual) : ServicioBase(db, clienteActual)
{
    public async Task<List<ConceptoRetencionDto>> ListarAsync(bool soloActivos, CancellationToken ct = default)
    {
        var conceptos = await Db.ConceptosRetencion.AsNoTracking()
            .Where(c => !soloActivos || c.Activo)
            .ToListAsync(ct);

        return conceptos
            .OrderBy(c => c.Impuesto).ThenBy(c => c.Codigo)
            .Select(c => new ConceptoRetencionDto(c.Id, c.Impuesto, c.Codigo, c.Descripcion, c.Jurisdiccion,
                c.AlicuotaInscripto, c.AlicuotaNoInscripto, c.MinimoNoSujeto, c.MinimoRetencion,
                c.UsaEscala, c.CalculoAutomatico, c.Activo))
            .ToList();
    }
}
