using GestionSaaS.Entidades;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Datos;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.CuentaCorriente;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Servicios;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Tests;

/// <summary>
/// Base SQLite en memoria (privada de cada test: no toca ningún archivo ni servidor) con un comercio,
/// sus conceptos de retención y un producto. Cada llamada a Servicios() usa un contexto nuevo,
/// como un request distinto de la Api.
/// </summary>
public sealed class Escenario : IDisposable
{
    private readonly SqliteConnection conexion = new("DataSource=:memory:");
    public ClienteFijo Cliente { get; } = new(Guid.NewGuid());
    public int ProductoId { get; }

    public Escenario(CondicionIva condicionComercio = CondicionIva.Monotributo)
    {
        conexion.Open();
        using var db = Contexto();
        db.Database.EnsureCreated();

        db.Clientes.Add(new Cliente { Id = Cliente.ClienteId, NombreComercio = "Comercio Test", Email = $"{Guid.NewGuid():N}@test.local",
                                      CondicionIva = condicionComercio, Cuit = "20-11111111-2" });
        db.ConceptosRetencion.AddRange(ConceptosRetencionIniciales.Crear(Cliente.ClienteId));
        var producto = new Producto { ClienteId = Cliente.ClienteId, CodigoSku = "000001", Nombre = "Yerba", PrecioVenta = 5000, CostoActual = 3000, StockActual = 10 };
        db.Productos.Add(producto);
        db.SaveChanges();
        ProductoId = producto.Id;
    }

    public AppDbContext Contexto() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexion).Options, Cliente);

    public sealed record Set(AppDbContext Db, ComprobanteProveedorServicio Comprobantes, OrdenPagoServicio Ordenes,
                             CuentaCorrienteProveedorServicio CuentaCorriente, CompraServicio Compras);

    public Set Servicios()
    {
        var db = Contexto();
        var comprobantes = new ComprobanteProveedorServicio(db, Cliente);
        return new Set(db, comprobantes, new OrdenPagoServicio(db, Cliente), new CuentaCorrienteProveedorServicio(db, Cliente),
                       new CompraServicio(db, Cliente, comprobantes));
    }

    public int ConceptoId(string codigo)
    {
        using var db = Contexto();
        return db.ConceptosRetencion.Single(c => c.Codigo == codigo).Id;
    }

    /// <summary>Proveedor RI inscripto con el concepto indicado (null = sin Ganancias).</summary>
    public int Proveedor(string nombre, string? conceptoCodigo = ConceptosRetencionIniciales.CodigoBienesMuebles,
                         CondicionIva condicion = CondicionIva.ResponsableInscripto, bool inscripto = true)
    {
        using var db = Contexto();
        var p = new Proveedor
        {
            ClienteId = Cliente.ClienteId, Nombre = nombre, CondicionIva = condicion, InscriptoGanancias = inscripto,
            ConceptoGananciasId = conceptoCodigo is null ? null : db.ConceptosRetencion.Single(c => c.Codigo == conceptoCodigo).Id
        };
        db.Proveedores.Add(p);
        db.SaveChanges();
        return p.Id;
    }

    private long numero = 1000;

    /// <summary>Factura A con IVA 21% sobre el neto indicado.</summary>
    public async Task<ComprobanteDto> Factura(int proveedorId, decimal neto, TipoComprobanteProveedor tipo = TipoComprobanteProveedor.Factura)
    {
        var s = Servicios();
        return await s.Comprobantes.CrearAsync(new ComprobanteCrearDto(
            proveedorId, tipo, LetraComprobante.A, 1, ++numero, DateTime.UtcNow.AddMinutes(-10), null, null, 0, 0,
            [new ComprobanteIvaDto(AlicuotaIva.Veintiuno, neto, null)], null, null, null));
    }

    /// <summary>Previsualiza y emite la orden pagando el neto por transferencia.</summary>
    public async Task<OrdenPagoDto> Pagar(int proveedorId, IEnumerable<(int ComprobanteId, decimal Importe)> comprobantes,
                                          decimal anticipo = 0, List<CreditoAplicadoDto>? creditos = null,
                                          List<RetencionManualDto>? manuales = null)
    {
        var dto = new OrdenPagoCrearDto(proveedorId, DateTime.UtcNow.AddMinutes(-5),
            comprobantes.Select(c => new ImputacionCrearDto(c.ComprobanteId, c.Importe)).ToList(), creditos, anticipo, null, manuales, null);
        var previa = await Servicios().Ordenes.PrevisualizarAsync(dto);
        var medios = previa.NetoAPagar > 0
            ? new List<MedioPagoCrearDto> { new(MedioPagoProveedor.Transferencia, previa.NetoAPagar, "op", null, null, null, null) }
            : [];
        return await Servicios().Ordenes.EmitirAsync(dto with { Medios = medios });
    }

    public async Task<ComprobanteDto> Comprobante(int id) => await Servicios().Comprobantes.ObtenerAsync(id);

    public AcumuladoRetencionMensual? Acumulado(int proveedorId, string codigo)
    {
        using var db = Contexto();
        return db.AcumuladosRetencion.AsNoTracking().Include(a => a.Concepto)
            .SingleOrDefault(a => a.ProveedorId == proveedorId && a.Concepto.Codigo == codigo);
    }

    public void Dispose() => conexion.Dispose();
}

public sealed class ClienteFijo(Guid id) : IClienteActual
{
    public Guid ClienteId { get; set; } = id;
}
