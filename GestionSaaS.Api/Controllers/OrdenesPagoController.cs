using GestionSaaS.Entidades.Comun;
using GestionSaaS.Negocio.CuentaCorriente;
using GestionSaaS.Negocio.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionSaaS.Api.Controllers;

[ApiController]
[Route("api/ordenes-pago")]
[Authorize(Roles = Constantes.RolCliente)]
public class OrdenesPagoController(OrdenPagoServicio servicio) : ControllerBase
{
    [HttpGet]
    public Task<List<OrdenPagoDto>> Listar([FromQuery] int? proveedorId, [FromQuery] DateTime? desde,
                                           [FromQuery] DateTime? hasta, CancellationToken ct) =>
        servicio.ListarAsync(proveedorId, desde, hasta, ct);

    [HttpGet("{id:int}")]
    public Task<OrdenPagoDto> Obtener(int id, CancellationToken ct) => servicio.ObtenerAsync(id, ct);

    /// <summary>Calcula retenciones y neto a pagar sin grabar nada (los medios todavía no hacen falta).</summary>
    [HttpPost("previsualizacion")]
    public Task<PrevisualizacionOrdenPagoDto> Previsualizar(OrdenPagoCrearDto dto, CancellationToken ct) =>
        servicio.PrevisualizarAsync(dto, ct);

    /// <summary>Emite la orden: los medios deben sumar exactamente el neto a pagar.</summary>
    [HttpPost]
    public async Task<ActionResult<OrdenPagoDto>> Emitir(OrdenPagoCrearDto dto, CancellationToken ct)
    {
        var orden = await servicio.EmitirAsync(dto, ct);
        return CreatedAtAction(nameof(Obtener), new { id = orden.Id }, orden);
    }

    /// <summary>Anula la orden: revierte imputaciones y acumulados. Enviar el RowVersion del último GET.</summary>
    [HttpPost("{id:int}/anulacion")]
    public Task<OrdenPagoDto> Anular(int id, AnulacionDto dto, CancellationToken ct) => servicio.AnularAsync(id, dto, ct);

    [HttpGet("retenciones/{retencionId:int}/certificado")]
    public Task<CertificadoRetencionDto> Certificado(int retencionId, CancellationToken ct) =>
        servicio.CertificadoAsync(retencionId, ct);
}
