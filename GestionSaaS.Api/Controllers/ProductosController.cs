using GestionSaaS.Api.Infraestructura;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Excepciones;
using GestionSaaS.Negocio.Servicios;
using GestionSaaS.Entidades.Comun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionSaaS.Api.Controllers;

[ApiController]
[Route("api/productos")]
[Authorize(Roles = Constantes.RolCliente)]
public class ProductosController(ProductoServicio servicio) : ControllerBase
{
    [HttpGet]
    public Task<List<ProductoDto>> Listar([FromQuery] string? buscar, [FromQuery] bool stockBajo, CancellationToken ct) =>
        servicio.ListarAsync(buscar, stockBajo, ct);

    [HttpGet("{id:int}")]
    public Task<ProductoDto> Obtener(int id, CancellationToken ct) => servicio.ObtenerAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<ProductoDto>> Crear(ProductoGuardarDto dto, CancellationToken ct)
    {
        var producto = await servicio.CrearAsync(dto, ct);
        return CreatedAtAction(nameof(Obtener), new { id = producto.Id }, producto);
    }

    [HttpPut("{id:int}")]
    public Task<ProductoDto> Actualizar(int id, ProductoGuardarDto dto, CancellationToken ct) =>
        servicio.ActualizarAsync(id, dto, ct);

    [HttpPost("{id:int}/ajuste-stock")]
    public Task<ProductoDto> AjustarStock(int id, AjusteStockDto dto, CancellationToken ct) =>
        servicio.AjustarStockAsync(id, dto, ct);

    /// <summary>Sube o reemplaza la foto (multipart/form-data, campo "archivo"). JPG, PNG o WebP, máx. 2 MB.</summary>
    [HttpPost("{id:int}/imagen")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimitePedidoImagen)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimitePedidoImagen)]
    [SinLecturaAutomaticaDeFormulario]
    public async Task<ProductoDto> SubirImagen(int id, CancellationToken ct)
    {
        // El formulario se lee acá (y no por model binding) para responder un mensaje claro si es demasiado grande
        IFormFile? archivo;
        try
        {
            archivo = (await Request.ReadFormAsync(ct)).Files.GetFile("archivo");
        }
        catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException)
        {
            throw new NegocioException($"La imagen no puede superar {ProductoServicio.TamanoMaximoImagen / 1024 / 1024} MB.");
        }

        await using var contenido = archivo?.OpenReadStream();
        return await servicio.CambiarImagenAsync(id, contenido, archivo?.Length ?? 0, ct);
    }

    [HttpDelete("{id:int}/imagen")]
    public Task<ProductoDto> QuitarImagen(int id, CancellationToken ct) => servicio.QuitarImagenAsync(id, ct);

    // Margen sobre los 2 MB para que un archivo un poco más grande reciba el mensaje claro del servicio
    private const int LimitePedidoImagen = ProductoServicio.TamanoMaximoImagen * 2;

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id, CancellationToken ct)
    {
        await servicio.EliminarAsync(id, ct);
        return NoContent();
    }
}
