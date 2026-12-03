namespace GestionSaaS.Negocio.Almacenamiento;

/// <summary>
/// Dónde se guardan los archivos de imagen. En la base solo queda la URL que devuelve GuardarAsync.
/// Hoy: AlmacenamientoLocalImagenes (carpeta wwwroot/uploads de la Api).
/// En producción se reemplaza por otra implementación (Cloudflare R2, S3…) sin tocar Negocio ni la vista.
/// </summary>
public interface IAlmacenamientoImagenes
{
    /// <summary>Guarda la imagen con un nombre único y devuelve su URL pública.</summary>
    /// <param name="extension">Extensión con punto (".jpg", ".png", ".webp"), ya validada por el contenido.</param>
    /// <param name="carpeta">Agrupador lógico, por ejemplo "productos".</param>
    Task<string> GuardarAsync(Stream contenido, string extension, string carpeta, CancellationToken ct = default);

    /// <summary>Borra la imagen de esa URL. Si no existe o no es de este almacenamiento, no hace nada.</summary>
    Task EliminarAsync(string url, CancellationToken ct = default);
}
