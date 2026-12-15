using GestionSaaS.Entidades.Comun;
using GestionSaaS.Negocio.CuentaCorriente;
using GestionSaaS.Negocio.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionSaaS.Api.Controllers;

[ApiController]
[Route("api/conceptos-retencion")]
[Authorize(Roles = Constantes.RolCliente)]
public class ConceptosRetencionController(ConceptoRetencionServicio servicio) : ControllerBase
{
    [HttpGet]
    public Task<List<ConceptoRetencionDto>> Listar([FromQuery] bool soloActivos, CancellationToken ct) =>
        servicio.ListarAsync(soloActivos, ct);
}
