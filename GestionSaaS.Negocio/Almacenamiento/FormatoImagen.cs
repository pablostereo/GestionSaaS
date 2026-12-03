namespace GestionSaaS.Negocio.Almacenamiento;

/// <summary>Reconoce el formato de una imagen por sus primeros bytes ("firma"), no por el nombre del archivo.</summary>
public static class FormatoImagen
{
    /// <returns>".jpg", ".png" o ".webp"; null si no es ninguno de esos formatos.</returns>
    public static string? Detectar(ReadOnlySpan<byte> datos)
    {
        // JPEG: FF D8 FF
        if (datos.Length >= 3 && datos[0] == 0xFF && datos[1] == 0xD8 && datos[2] == 0xFF)
            return ".jpg";

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (datos.Length >= 8 && datos[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return ".png";

        // WebP: "RIFF" + tamaño (4 bytes) + "WEBP"
        if (datos.Length >= 12 && datos[..4].SequenceEqual("RIFF"u8) && datos[8..12].SequenceEqual("WEBP"u8))
            return ".webp";

        return null;
    }
}
