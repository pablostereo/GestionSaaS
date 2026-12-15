using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.CuentaCorriente;
using GestionSaaS.Negocio.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionSaaS.Api.Controllers;

/// <summary>Facturas, notas de débito/crédito y ajustes internos de proveedores.</summary>
[ApiController]
[Route("api/comprobantes-proveedor")]
[Authorize(Roles = Constantes.RolCliente)]
public class ComprobantesProveedorController(ComprobanteProveedorServicio servicio) : ControllerBase
{
    [HttpGet]
    public Task<List<ComprobanteDto>> Listar([FromQuery] int? proveedorId, [FromQuery] TipoComprobanteProveedor? tipo,
                                             [FromQuery] bool soloPendientes, [FromQuery] DateTime? desde,
                                             [FromQuery] DateTime? hasta, CancellationToken ct) =>
        servicio.ListarAsync(proveedorId, tipo, soloPendientes, desde, hasta, ct);

    [HttpGet("{id:int}")]
    public Task<ComprobanteDto> Obtener(int id, CancellationToken ct) => servicio.ObtenerAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<ComprobanteDto>> Crear(ComprobanteCrearDto dto, CancellationToken ct)
    {
        var comprobante = await servicio.CrearAsync(dto, ct);
        return CreatedAtAction(nameof(Obtener), new { id = comprobante.Id }, comprobante);
    }

    /// <summary>Anula sin borrar. Enviar el RowVersion del último GET: si cambió, responde 409.</summary>
    [HttpPost("{id:int}/anulacion")]
    public Task<ComprobanteDto> Anular(int id, AnulacionDto dto, CancellationToken ct) => servicio.AnularAsync(id, dto, ct);

    /// <summary>Aplica NC, créditos internos o anticipos a comprobantes de débito, sin orden de pago.</summary>
    [HttpPost("aplicaciones")]
    public Task<List<ComprobanteDto>> AplicarCreditos(AplicarCreditosDto dto, CancellationToken ct) =>
        servicio.AplicarCreditosAsync(dto, ct);

    /// <summary>Deshace la aplicación de un crédito. Los pagos de una orden se deshacen anulando la orden.</summary>
    [HttpDelete("imputaciones/{id:int}")]
    public async Task<IActionResult> Desaplicar(int id, CancellationToken ct)
    {
        await servicio.DesaplicarCreditoAsync(id, ct);
        return NoContent();
    }
}
