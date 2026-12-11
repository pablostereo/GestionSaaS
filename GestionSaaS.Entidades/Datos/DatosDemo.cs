using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Enums;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Entidades.Datos;

/// <summary>
/// Datos de prueba para arrancar el sistema con una base vacía:
/// administrador + "Comercio Demo" con proveedores, productos y 30 días de historia
/// (compras, ventas, gastos y cuenta corriente de proveedores) para que todas las pantallas y estadísticas tengan datos.
/// </summary>
public static class DatosDemo
{
    /// <summary>
    /// Subir este número cuando cambien los datos demo: en SQLite la base se respalda
    /// y se vuelve a crear al iniciar la Api (igual que cuando cambian las entidades).
    /// </summary>
    public const int Version = 3;

    /// <param name="hashear">Función que hashea contraseñas (la provee la capa de Negocio).</param>
    public static async Task CargarAsync(AppDbContext db, Func<string, string> hashear)
    {
        // --- Administrador ---
        if (!await db.Usuarios.AnyAsync(u => u.Rol == RolUsuario.Admin))
        {
            db.Usuarios.Add(new Usuario
            {
                Email = Constantes.AdminDemoEmail,
                Nombre = "Administrador",
                ContrasenaHash = hashear(Constantes.AdminDemoContrasena),
                Rol = RolUsuario.Admin
            });
            await db.SaveChangesAsync();
        }

        // --- Cliente demo (solo si no existe) ---
        if (await db.Clientes.AnyAsync(c => c.Id == Constantes.ClienteDemoId))
            return;

        var id = Constantes.ClienteDemoId;
        var ahora = DateTime.UtcNow;

        db.Clientes.Add(new Cliente
        {
            Id = id,
            NombreComercio = "Comercio Demo",
            Email = Constantes.ClienteDemoEmail,
            FechaAlta = ahora.AddDays(-90),
            RazonSocial = "Comercio Demo de Juan Pérez",
            Cuit = "20-30111222-3",
            CondicionIva = CondicionIva.Monotributo
        });

        var conceptos = ConceptosRetencionIniciales.Crear(id);
        db.ConceptosRetencion.AddRange(conceptos);

        db.Usuarios.Add(new Usuario
        {
            Email = Constantes.ClienteDemoEmail,
            Nombre = "Comercio Demo",
            ContrasenaHash = hashear(Constantes.ClienteDemoContrasena),
            Rol = RolUsuario.Cliente,
            ClienteId = id,
            FechaAlta = ahora.AddDays(-90)
        });

        HistorialDemo.Generar(db, id, ahora, conceptos);

        await db.SaveChangesAsync();
    }
}
