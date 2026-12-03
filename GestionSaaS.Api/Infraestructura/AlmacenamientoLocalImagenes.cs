using System.Text.RegularExpressions;
using GestionSaaS.Negocio.Almacenamiento;

namespace GestionSaaS.Api.Infraestructura;

/// <summary>
/// Guarda las imágenes en disco, en wwwroot/uploads/{carpeta}/{guid}.{ext}, y las publica en /uploads/...
/// Pensado para desarrollo o un solo servidor. Para producción: otra implementación de
/// IAlmacenamientoImagenes (R2 / S3) registrada en Program.cs.
/// </summary>
public partial class AlmacenamientoLocalImagenes(IWebHostEnvironment env, ILogger<AlmacenamientoLocalImagenes> logger)
    : IAlmacenamientoImagenes
{
    /// <summary>Prefijo de las URLs públicas (Program.cs sirve esta ruta como archivos estáticos).</summary>
    public const string RutaPublica = "/uploads";

    /// <summary>Carpeta física: {ContentRoot}/wwwroot/uploads.</summary>
    public static string CarpetaFisica(IWebHostEnvironment env) =>
        Path.Combine(env.ContentRootPath, "wwwroot", "uploads");

    private readonly string raiz = Path.GetFullPath(CarpetaFisica(env));

    public async Task<string> GuardarAsync(Stream contenido, string extension, string carpeta, CancellationToken ct = default)
    {
        if (!NombreSeguro().IsMatch(carpeta) || !NombreSeguro().IsMatch(extension.TrimStart('.')))
            throw new ArgumentException("Carpeta o extensión inválida.");

        var directorio = Path.Combine(raiz, carpeta);
        Directory.CreateDirectory(directorio);

        var nombre = $"{Guid.NewGuid():N}{extension}";
        await using (var archivo = new FileStream(Path.Combine(directorio, nombre), FileMode.CreateNew, FileAccess.Write))
            await contenido.CopyToAsync(archivo, ct);

        return $"{RutaPublica}/{carpeta}/{nombre}";
    }

    public Task EliminarAsync(string url, CancellationToken ct = default)
    {
        if (!url.StartsWith(RutaPublica + "/", StringComparison.Ordinal))
            return Task.CompletedTask;   // no es un archivo de este almacenamiento

        // Evita que una URL manipulada ("../") borre algo fuera de wwwroot/uploads
        var ruta = Path.GetFullPath(Path.Combine(raiz, url[(RutaPublica.Length + 1)..]));
        if (!ruta.StartsWith(raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return Task.CompletedTask;

        try
        {
            File.Delete(ruta);   // no falla si ya no existe
        }
        catch (IOException ex)
        {
            // Un archivo que no se pudo borrar no debe hacer fallar la operación del usuario
            logger.LogWarning(ex, "No se pudo borrar la imagen {Ruta}", ruta);
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogWarning(ex, "No se pudo borrar la imagen {Ruta}", ruta);
        }

        return Task.CompletedTask;
    }

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex NombreSeguro();
}
