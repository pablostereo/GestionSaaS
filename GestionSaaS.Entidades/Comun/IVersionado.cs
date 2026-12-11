namespace GestionSaaS.Entidades.Comun;

/// <summary>
/// Entidad con concurrencia optimista: dos operaciones simultáneas no pueden pisarse
/// (stock de un producto, saldo de un comprobante, acumulado de retenciones…).
/// SQL Server genera el RowVersion solo; en SQLite/Memoria lo genera AppDbContext.SaveChangesAsync.
/// </summary>
public interface IVersionado
{
    byte[] RowVersion { get; set; }
}
