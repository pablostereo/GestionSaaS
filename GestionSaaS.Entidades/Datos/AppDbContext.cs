using GestionSaaS.Entidades.Comun;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Entidades.Datos;

public class AppDbContext : DbContext
{
    private readonly IClienteActual _clienteActual;

    public AppDbContext(DbContextOptions<AppDbContext> options, IClienteActual clienteActual)
        : base(options)
    {
        _clienteActual = clienteActual;
    }

    // EF lo evalúa por instancia de contexto (por request)
    private Guid ClienteId => _clienteActual.ClienteId;

    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Venta> Ventas => Set<Venta>();
    public DbSet<DetalleVenta> DetallesVenta => Set<DetalleVenta>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<Compra> Compras => Set<Compra>();
    public DbSet<DetalleCompra> DetallesCompra => Set<DetalleCompra>();
    public DbSet<Gasto> Gastos => Set<Gasto>();

    // Cuenta corriente de proveedores, órdenes de pago y retenciones
    public DbSet<ComprobanteProveedor> ComprobantesProveedor => Set<ComprobanteProveedor>();
    public DbSet<ComprobanteProveedorIva> ComprobantesProveedorIva => Set<ComprobanteProveedorIva>();
    public DbSet<ComprobanteProveedorTributo> ComprobantesProveedorTributo => Set<ComprobanteProveedorTributo>();
    public DbSet<OrdenPago> OrdenesPago => Set<OrdenPago>();
    public DbSet<OrdenPagoMedio> OrdenesPagoMedios => Set<OrdenPagoMedio>();
    public DbSet<OrdenPagoRetencion> OrdenesPagoRetenciones => Set<OrdenPagoRetencion>();
    public DbSet<ImputacionProveedor> ImputacionesProveedor => Set<ImputacionProveedor>();
    public DbSet<ConceptoRetencion> ConceptosRetencion => Set<ConceptoRetencion>();
    public DbSet<EscalaRetencion> EscalasRetencion => Set<EscalaRetencion>();
    public DbSet<ExclusionRetencion> ExclusionesRetencion => Set<ExclusionRetencion>();
    public DbSet<AcumuladoRetencionMensual> AcumuladosRetencion => Set<AcumuladoRetencionMensual>();

    // Todas las fechas se guardan en UTC y se leen marcadas como UTC
    // (SQLite y SQL Server no guardan el "Kind" del DateTime)
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<FechaUtcConverter>();
    }

    private sealed class FechaUtcConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---------- Cliente ----------
        modelBuilder.Entity<Cliente>(e =>
        {
            e.ToTable("Clientes");
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.CondicionIva).HasConversion<string>().HasMaxLength(30);
        });

        // ---------- Usuario ----------
        // Sin filtro por cliente: el login necesita buscar usuarios de todos los clientes
        modelBuilder.Entity<Usuario>(e =>
        {
            e.ToTable("Usuarios");
            e.HasIndex(x => x.Email).IsUnique();

            e.Property(x => x.Rol)
             .HasConversion<string>()
             .HasMaxLength(20);

            e.HasOne(x => x.Cliente)
             .WithMany(c => c.Usuarios)
             .HasForeignKey(x => x.ClienteId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Producto ----------
        modelBuilder.Entity<Producto>(e =>
        {
            e.ToTable("Productos");

            e.HasOne(x => x.Cliente)
             .WithMany(c => c.Productos)
             .HasForeignKey(x => x.ClienteId)
             .OnDelete(DeleteBehavior.Restrict);

            // SKU único por cliente (no global)
            e.HasIndex(x => new { x.ClienteId, x.CodigoSku }).IsUnique();
            e.HasIndex(x => new { x.ClienteId, x.Nombre });

            e.HasQueryFilter(x => x.ClienteId == ClienteId);
        });

        // ---------- Venta ----------
        modelBuilder.Entity<Venta>(e =>
        {
            e.ToTable("Ventas");

            e.Property(x => x.MedioPago)
             .HasConversion<string>()
             .HasMaxLength(30);

            e.HasOne(x => x.Cliente)
             .WithMany(c => c.Ventas)
             .HasForeignKey(x => x.ClienteId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.ClienteId, x.Fecha });

            e.HasQueryFilter(x => x.ClienteId == ClienteId);
        });

        // ---------- DetalleVenta ----------
        modelBuilder.Entity<DetalleVenta>(e =>
        {
            e.ToTable("DetallesVenta");

            e.HasOne(x => x.Venta)
             .WithMany(v => v.Detalles)
             .HasForeignKey(x => x.VentaId)
             .OnDelete(DeleteBehavior.Cascade);   // borrar venta => borra sus líneas

            e.HasOne(x => x.Producto)
             .WithMany(p => p.DetallesVenta)
             .HasForeignKey(x => x.ProductoId)
             .OnDelete(DeleteBehavior.Restrict);  // no se borra un producto con ventas

            e.HasIndex(x => x.ProductoId);

            // Hereda el cliente desde la cabecera de la venta
            e.HasQueryFilter(x => x.Venta.ClienteId == ClienteId);
        });

        // ---------- Proveedor ----------
        modelBuilder.Entity<Proveedor>(e =>
        {
            e.ToTable("Proveedores");

            e.HasOne(x => x.Cliente)
             .WithMany(c => c.Proveedores)
             .HasForeignKey(x => x.ClienteId)
             .OnDelete(DeleteBehavior.Restrict);

            // Nombre único por cliente
            e.HasIndex(x => new { x.ClienteId, x.Nombre }).IsUnique();

            e.Property(x => x.CondicionIva).HasConversion<string>().HasMaxLength(30);

            e.HasOne(x => x.ConceptoGanancias)
             .WithMany()
             .HasForeignKey(x => x.ConceptoGananciasId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(x => x.ClienteId == ClienteId);
        });

        // ---------- Compra (reposición de mercadería) ----------
        modelBuilder.Entity<Compra>(e =>
        {
            e.ToTable("Compras");

            e.HasOne(x => x.Proveedor)
             .WithMany(p => p.Compras)
             .HasForeignKey(x => x.ProveedorId)
             .OnDelete(DeleteBehavior.Restrict);  // no se borra un proveedor con compras

            e.HasOne(x => x.Cliente)
             .WithMany(c => c.Compras)
             .HasForeignKey(x => x.ClienteId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.ClienteId, x.Fecha });

            e.HasQueryFilter(x => x.ClienteId == ClienteId);
        });

        // ---------- DetalleCompra ----------
        modelBuilder.Entity<DetalleCompra>(e =>
        {
            e.ToTable("DetallesCompra");

            e.HasOne(x => x.Compra)
             .WithMany(c => c.Detalles)
             .HasForeignKey(x => x.CompraId)
             .OnDelete(DeleteBehavior.Cascade);   // borrar compra => borra sus líneas

            e.HasOne(x => x.Producto)
             .WithMany(p => p.DetallesCompra)
             .HasForeignKey(x => x.ProductoId)
             .OnDelete(DeleteBehavior.Restrict);  // no se borra un producto con compras

            e.HasIndex(x => x.ProductoId);

            // Hereda el cliente desde la cabecera de la compra
            e.HasQueryFilter(x => x.Compra.ClienteId == ClienteId);
        });

        // ---------- Gasto (egreso operativo, no toca stock) ----------
        modelBuilder.Entity<Gasto>(e =>
        {
            e.ToTable("Gastos");

            e.Property(x => x.Categoria)
             .HasConversion<string>()
             .HasMaxLength(30);

            e.Property(x => x.MedioPago)
             .HasConversion<string>()
             .HasMaxLength(30);

            e.HasOne(x => x.Cliente)
             .WithMany(c => c.Gastos)
             .HasForeignKey(x => x.ClienteId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.ClienteId, x.Fecha });

            e.HasQueryFilter(x => x.ClienteId == ClienteId);
        });

        ConfigurarCuentaCorrienteProveedores(modelBuilder);

        // RowVersion: SQL Server lo genera solo; en SQLite/Memoria lo genera SaveChangesAsync
        if (!Database.IsSqlServer())
        {
            foreach (var tipo in modelBuilder.Model.GetEntityTypes().Where(t => typeof(IVersionado).IsAssignableFrom(t.ClrType)))
                modelBuilder.Entity(tipo.ClrType).Property(nameof(IVersionado.RowVersion)).ValueGeneratedNever();
        }
    }

    /// <summary>
    /// Cuenta corriente de proveedores. Reglas de modelo:
    /// - Las cabeceras pertenecen a un cliente (FK a Clientes + filtro global); las líneas heredan el filtro.
    /// - Enums como texto. Referencias: Restrict. Líneas de detalle: Cascade.
    /// - Nada se borra en cascada desde un comprobante u orden con imputaciones: se anulan.
    /// </summary>
    private void ConfigurarCuentaCorrienteProveedores(ModelBuilder modelBuilder)
    {
        // ---------- ComprobanteProveedor ----------
        modelBuilder.Entity<ComprobanteProveedor>(e =>
        {
            e.ToTable("ComprobantesProveedor");
            PerteneceACliente(e);

            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Letra).HasConversion<string>().HasMaxLength(1);

            e.HasOne(x => x.Proveedor)
             .WithMany(p => p.Comprobantes)
             .HasForeignKey(x => x.ProveedorId)
             .OnDelete(DeleteBehavior.Restrict);

            // Una compra se factura una sola vez (los NULL no cuentan para el índice único)
            e.HasOne(x => x.Compra)
             .WithOne(c => c.Factura)
             .HasForeignKey<ComprobanteProveedor>(x => x.CompraId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.ConceptoGanancias)
             .WithMany()
             .HasForeignKey(x => x.ConceptoGananciasId)
             .OnDelete(DeleteBehavior.Restrict);

            // No cargar dos veces el mismo comprobante del proveedor
            e.HasIndex(x => new { x.ClienteId, x.ProveedorId, x.Tipo, x.Letra, x.PuntoVenta, x.Numero }).IsUnique();
            e.HasIndex(x => new { x.ClienteId, x.ProveedorId, x.FechaEmision });
            e.HasIndex(x => new { x.ClienteId, x.FechaContable });
        });

        modelBuilder.Entity<ComprobanteProveedorIva>(e =>
        {
            e.ToTable("ComprobantesProveedorIva");
            e.Property(x => x.Alicuota).HasConversion<string>().HasMaxLength(30);
            e.HasOne(x => x.Comprobante)
             .WithMany(c => c.Alicuotas)
             .HasForeignKey(x => x.ComprobanteProveedorId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.Comprobante.ClienteId == ClienteId);
        });

        modelBuilder.Entity<ComprobanteProveedorTributo>(e =>
        {
            e.ToTable("ComprobantesProveedorTributo");
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(30);
            e.HasOne(x => x.Comprobante)
             .WithMany(c => c.Tributos)
             .HasForeignKey(x => x.ComprobanteProveedorId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.Comprobante.ClienteId == ClienteId);
        });

        // ---------- OrdenPago ----------
        modelBuilder.Entity<OrdenPago>(e =>
        {
            e.ToTable("OrdenesPago");
            PerteneceACliente(e);

            e.HasOne(x => x.Proveedor)
             .WithMany(p => p.OrdenesPago)
             .HasForeignKey(x => x.ProveedorId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.ClienteId, x.Numero }).IsUnique();
            e.HasIndex(x => new { x.ClienteId, x.ProveedorId, x.Fecha });
            e.HasIndex(x => new { x.ClienteId, x.Fecha });
        });

        modelBuilder.Entity<OrdenPagoMedio>(e =>
        {
            e.ToTable("OrdenesPagoMedios");
            e.Property(x => x.Medio).HasConversion<string>().HasMaxLength(30);
            e.HasOne(x => x.OrdenPago)
             .WithMany(o => o.Medios)
             .HasForeignKey(x => x.OrdenPagoId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.OrdenPago.ClienteId == ClienteId);
        });

        modelBuilder.Entity<OrdenPagoRetencion>(e =>
        {
            e.ToTable("OrdenesPagoRetenciones");
            PerteneceACliente(e);

            e.HasOne(x => x.OrdenPago)
             .WithMany(o => o.Retenciones)
             .HasForeignKey(x => x.OrdenPagoId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Concepto)
             .WithMany()
             .HasForeignKey(x => x.ConceptoRetencionId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.ClienteId, x.NumeroCertificado }).IsUnique();
        });

        // ---------- ImputacionProveedor ----------
        modelBuilder.Entity<ImputacionProveedor>(e =>
        {
            e.ToTable("ImputacionesProveedor", t => t.HasCheckConstraint(
                "CK_ImputacionesProveedor_UnCredito",
                "(OrdenPagoId IS NOT NULL AND ComprobanteCreditoId IS NULL) OR (OrdenPagoId IS NULL AND ComprobanteCreditoId IS NOT NULL)"));
            PerteneceACliente(e);

            e.HasOne(x => x.ComprobanteDebito)
             .WithMany(c => c.ImputacionesRecibidas)
             .HasForeignKey(x => x.ComprobanteDebitoId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.ComprobanteCredito)
             .WithMany(c => c.ImputacionesAplicadas)
             .HasForeignKey(x => x.ComprobanteCreditoId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.OrdenPago)
             .WithMany(o => o.Imputaciones)
             .HasForeignKey(x => x.OrdenPagoId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.ComprobanteDebitoId);
            e.HasIndex(x => x.ComprobanteCreditoId);
            e.HasIndex(x => x.OrdenPagoId);
        });

        // ---------- Retenciones: configuración ----------
        modelBuilder.Entity<ConceptoRetencion>(e =>
        {
            e.ToTable("ConceptosRetencion");
            PerteneceACliente(e);
            e.Property(x => x.Impuesto).HasConversion<string>().HasMaxLength(30);
            e.HasIndex(x => new { x.ClienteId, x.Impuesto, x.Codigo, x.Jurisdiccion }).IsUnique();
        });

        modelBuilder.Entity<EscalaRetencion>(e =>
        {
            e.ToTable("EscalasRetencion");
            e.HasOne(x => x.Concepto)
             .WithMany(c => c.Escala)
             .HasForeignKey(x => x.ConceptoRetencionId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.Concepto.ClienteId == ClienteId);
        });

        modelBuilder.Entity<ExclusionRetencion>(e =>
        {
            e.ToTable("ExclusionesRetencion");
            PerteneceACliente(e);
            e.Property(x => x.Impuesto).HasConversion<string>().HasMaxLength(30);
            e.HasOne(x => x.Proveedor)
             .WithMany(p => p.Exclusiones)
             .HasForeignKey(x => x.ProveedorId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ClienteId, x.ProveedorId, x.Impuesto, x.VigenciaDesde });
        });

        modelBuilder.Entity<AcumuladoRetencionMensual>(e =>
        {
            e.ToTable("AcumuladosRetencion");
            PerteneceACliente(e);
            e.HasOne(x => x.Proveedor)
             .WithMany()
             .HasForeignKey(x => x.ProveedorId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Concepto)
             .WithMany()
             .HasForeignKey(x => x.ConceptoRetencionId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ClienteId, x.ProveedorId, x.ConceptoRetencionId, x.Periodo }).IsUnique();
        });
    }

    /// <summary>FK a Clientes (sin navegación) + filtro global por cliente.</summary>
    private void PerteneceACliente<T>(EntityTypeBuilder<T> e) where T : class, IEntidadCliente
    {
        e.HasOne<Cliente>()
         .WithMany()
         .HasForeignKey(x => x.ClienteId)
         .OnDelete(DeleteBehavior.Restrict);

        e.HasQueryFilter(x => x.ClienteId == ClienteId);
    }

    // Completa el ClienteId en los registros nuevos y bloquea cambios de cliente
    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var entry in ChangeTracker.Entries<IEntidadCliente>())
        {
            if (entry.State == EntityState.Added && entry.Entity.ClienteId == Guid.Empty)
                entry.Entity.ClienteId = ClienteId;

            if (entry.State == EntityState.Modified)
                entry.Property(x => x.ClienteId).IsModified = false;
        }

        // Concurrencia optimista fuera de SQL Server: nueva versión en cada cambio
        if (!Database.IsSqlServer())
        {
            foreach (var entry in ChangeTracker.Entries<IVersionado>())
                if (entry.State is EntityState.Added or EntityState.Modified)
                    entry.Entity.RowVersion = Guid.NewGuid().ToByteArray();
        }

        return base.SaveChangesAsync(ct);
    }
}
