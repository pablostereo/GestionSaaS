using GestionSaaS.Negocio.CuentaCorriente;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Servicios;
using GestionSaaS.Entidades.Comun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionSaaS.Api.Controllers;

/// <summary>Compras de reposición de mercadería (suman stock) y su factura del proveedor.</summary>
[ApiController]
[Route("api/compras")]
[Authorize(Roles = Constantes.RolCliente)]
public class ComprasController(CompraServicio servicio, ComprobanteProveedorServicio comprobantes) : ControllerBase
{
    /// <param name="sinFacturar">true = solo las compras que todavía no tienen factura del proveedor.</param>
    [HttpGet]
    public Task<List<CompraDto>> Listar([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta,
                                        [FromQuery] int? proveedorId, [FromQuery] bool sinFacturar, CancellationToken ct) =>
        servicio.ListarAsync(desde, hasta, proveedorId, ct, sinFacturar);

    [HttpGet("{id:int}")]
    public Task<CompraDto> Obtener(int id, CancellationToken ct) => servicio.ObtenerAsync(id, ct);

    /// <summary>
    /// true: los costos se cargan con IVA incluido (el comercio no computa crédito fiscal).
    /// false: el comercio es Responsable Inscripto y los costos se cargan netos; el IVA va en la factura.
    /// </summary>
    [HttpGet("costo-incluye-iva")]
    public async Task<CostoIncluyeIvaDto> CostoIncluyeIva(CancellationToken ct) =>
        new(await servicio.CostoIncluyeIvaAsync(ct));

    /// <summary>Registra la compra (suma stock). Si trae factura, se graba en la misma transacción.</summary>
    [HttpPost]
    public async Task<ActionResult<CompraDto>> Registrar(CompraCrearDto dto, CancellationToken ct)
    {
        var compra = await servicio.RegistrarAsync(dto, ct);
        return CreatedAtAction(nameof(Obtener), new { id = compra.Id }, compra);
    }

    /// <summary>Carga la factura de una compra ya registrada que no tenía.</summary>
    [HttpPost("{id:int}/factura")]
    public async Task<ActionResult<ComprobanteDto>> Facturar(int id, FacturaDeCompraDto dto, CancellationToken ct)
    {
        var factura = await comprobantes.FacturarCompraAsync(id, dto, ct);
        return CreatedAtAction(nameof(ComprobantesProveedorController.Obtener), "ComprobantesProveedor", new { id = factura.Id }, factura);
    }
}
