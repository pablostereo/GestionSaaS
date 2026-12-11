using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Negocio.Excepciones;

/// <summary>Reconoce errores de la base sin depender del proveedor (SQLite / SQL Server).</summary>
public static class ErroresBaseDatos
{
    /// <summary>Violación de un índice único (número repetido grabado al mismo tiempo por otra operación).</summary>
    public static bool EsDuplicado(DbUpdateException ex)
    {
        var mensaje = ex.InnerException?.Message ?? ex.Message;
        return mensaje.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("duplicate key", StringComparison.OrdinalIgnoreCase);
    }
}
