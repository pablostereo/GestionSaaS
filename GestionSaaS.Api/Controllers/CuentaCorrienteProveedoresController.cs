using GestionSaaS.Entidades.Comun;
using GestionSaaS.Negocio.CuentaCorriente;
using GestionSaaS.Negocio.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionSaaS.Api.Controllers;

[ApiController]
[Route("api/cuenta-corriente-proveedores")]
[Authorize(Roles = Constantes.RolCliente)]
public class CuentaCorrienteProveedoresController(CuentaCorrienteProveedorServicio servicio) : ControllerBase
{
    /// <summary>Deuda, saldo a favor, vencido y próximo vencimiento de cada proveedor.</summary>
    [HttpGet("saldos")]
    public Task<List<SaldoProveedorDto>> Saldos([FromQuery] bool incluirSinMovimientos, CancellationToken ct) =>
        servicio.SaldosAsync(incluirSinMovimientos, ct);

    /// <summary>Movimientos con saldo acumulado, comprobantes pendientes y anticipos de un proveedor.</summary>
    [HttpGet("{proveedorId:int}")]
    public Task<CuentaCorrienteDto> Obtener(int proveedorId, [FromQuery] DateTime? desde, [FromQuery] DateTime? hasta,
                                            CancellationToken ct) =>
        servicio.ObtenerAsync(proveedorId, desde, hasta, ct);
}
