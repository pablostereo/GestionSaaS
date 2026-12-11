using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Entidades.Datos;

/// <summary>
/// Simula 30 días de operación del Comercio Demo, en orden cronológico:
/// stock inicial → compras (suben el costo) → actualización de precios → ventas → gastos.
/// Cada venta congela el costo que tenía el producto en su fecha simulada, así que
/// stock, costos, ventas y estadísticas quedan consistentes entre sí.
/// Usa una semilla fija: siempre genera los mismos datos (relativos a la fecha de hoy).
/// </summary>
internal static class HistorialDemo
{
    private const int Dias = 30;
    private const int VentasObjetivo = 55;

    // Peso de cada día (lunes..domingo): más movimiento viernes y sábado
    private static readonly double[] PesoDia = [0.8, 0.8, 0.9, 1.0, 1.3, 1.7, 1.0];

    // Franjas horarias locales (hora desde, hora hasta, peso): mañana, mediodía, tarde y noche
    private static readonly (int Desde, int Hasta, double Peso)[] Franjas =
        [(8, 10, 0.12), (10, 12, 0.22), (12, 14, 0.10), (14, 16, 0.05), (16, 18, 0.16), (18, 20, 0.22), (20, 22, 0.13)];

    private sealed record ProductoDemo(
        string Nombre, decimal Precio, decimal Costo, decimal StockInicial, decimal StockMinimo, double Popularidad);

    // Popularidad 0 = no se vende en el período (para "Productos sin rotación")
    private static readonly ProductoDemo[] Catalogo =
    [
        new("Yerba 1kg",              4500, 3200, 30, 10, 3.0),
        new("Azúcar 1kg",             1500, 1000, 20, 10, 2.0),
        new("Gaseosa 2.25L",          2800, 1900, 30,  8, 3.0),
        new("Lavandina 1L",           1200,  750, 20,  5, 1.2),
        new("Fideos 500g",            1300,  850, 30, 10, 2.2),
        new("Arroz 1kg",              1700, 1150, 15,  8, 1.5),
        new("Galletitas 300g",        1100,  700, 35, 12, 2.5),
        new("Café molido 250g",       5200, 3800, 10,  6, 1.0),
        new("Aceite de oliva 500ml",  9800, 7200,  6,  2, 0.0),
        new("Pilas AA x4",            3500, 2400, 12,  4, 0.0)
    ];

    public static void Generar(AppDbContext db, Guid clienteId, DateTime ahoraUtc, List<ConceptoRetencion> conceptos)
    {
        var azar = new Random(20261113);
        var offset = TimeSpan.FromMinutes(Constantes.UtcOffsetMinutosPorDefecto);
        var hoyLocal = (ahoraUtc + offset).Date;
        DateTime AUtc(DateTime local) => DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);

        // ---------- Proveedores ----------
        var bienes = conceptos.Single(c => c.Codigo == ConceptosRetencionIniciales.CodigoBienesMuebles);
        var servicios = conceptos.Single(c => c.Codigo == ConceptosRetencionIniciales.CodigoServicios);

        var norte = new Proveedor { ClienteId = clienteId, Nombre = "Distribuidora Norte", Cuit = "30-71234567-8", Telefono = "11 4555-1234", Email = "pedidos@distnorte.local",
                                    RazonSocial = "Distribuidora Norte S.A.", Domicilio = "Av. Rivadavia 1200, CABA", ConceptoGanancias = bienes };
        var sur = new Proveedor { ClienteId = clienteId, Nombre = "Mayorista Sur", Cuit = "30-70987654-3", Telefono = "11 4777-9876", Email = "ventas@mayoristasur.local",
                                  RazonSocial = "Mayorista Sur S.R.L.", ConceptoGanancias = bienes };
        var centro = new Proveedor { ClienteId = clienteId, Nombre = "Insumos del Centro", Cuit = "20-27555444-2", Telefono = "11 4321-5678",
                                     CondicionIva = CondicionIva.Monotributo, ConceptoGanancias = bienes };
        var oeste = new Proveedor { ClienteId = clienteId, Nombre = "Almacén Mayorista Oeste", Cuit = "30-69888777-1", Telefono = "11 4600-1100", Activo = false,
                                    ConceptoGanancias = bienes };
        var fletes = new Proveedor { ClienteId = clienteId, Nombre = "Transportes Rápidos", Cuit = "30-71666333-9", Telefono = "11 4890-2200",
                                     RazonSocial = "Transportes Rápidos S.A.", ConceptoGanancias = servicios };
        db.Proveedores.AddRange(norte, sur, centro, oeste, fletes);

        // ---------- Productos (estado al inicio del período) ----------
        var productos = Catalogo.Select((c, i) => new Producto
        {
            ClienteId = clienteId,
            CodigoSku = (i + 1).ToString("D6"),
            Nombre = c.Nombre,
            PrecioVenta = c.Precio,
            CostoActual = c.Costo,
            StockActual = c.StockInicial,
            StockMinimo = c.StockMinimo
        }).ToArray();
        db.Productos.AddRange(productos);
        Producto P(string nombre) => productos.First(p => p.Nombre == nombre);

        // ---------- Eventos del período, en orden cronológico ----------
        var eventos = new List<(DateTime Local, Action Aplicar)>();

        // Una venta vieja (fuera del período) de las pilas: aparecen "sin rotación" con última venta
        eventos.Add((hoyLocal.AddDays(-47).AddHours(17.5), () => RegistrarVenta(db, clienteId, AUtc(hoyLocal.AddDays(-47).AddHours(17.5)),
            MedioPago.Efectivo, [(P("Pilas AA x4"), 2)])));

        // Compras: reponen stock y el costo sube entre 2% y 8% (inflación del proveedor).
        // Remito = Compra.NumeroComprobante; Factura = comprobante de proveedor vinculado (null = todavía sin facturar)
        var compras = new (int Dia, double Hora, Proveedor Proveedor, string Remito, string? Factura, (string Producto, decimal Cantidad)[] Items)[]
        {
            (-28, 9.5,  norte,  "R-0003-00008120", "A-0003-00012841", [("Yerba 1kg", 24), ("Azúcar 1kg", 20), ("Fideos 500g", 24)]),
            (-23, 10,   sur,    "R-0011-00002277", "A-0011-00004512", [("Gaseosa 2.25L", 24), ("Galletitas 300g", 30), ("Lavandina 1L", 12)]),
            (-17, 9,    centro, "R-0002-00000415", "C-0002-00000877", [("Arroz 1kg", 15), ("Café molido 250g", 8), ("Fideos 500g", 20)]),
            (-12, 11,   norte,  "R-0003-00008377", "A-0003-00013102", [("Yerba 1kg", 24), ("Azúcar 1kg", 10), ("Galletitas 300g", 20)]),
            (-7,  9.5,  sur,    "R-0011-00002390", "A-0011-00004790", [("Gaseosa 2.25L", 24), ("Lavandina 1L", 10), ("Arroz 1kg", 10)]),
            (-3,  10.5, norte,  "R-0003-00008611", null,              [("Yerba 1kg", 18), ("Fideos 500g", 12), ("Galletitas 300g", 15)])
        };
        var facturasDeCompras = new Dictionary<int, ComprobanteProveedor>();   // día → factura
        foreach (var c in compras)
        {
            var local = hoyLocal.AddDays(c.Dia).AddHours(c.Hora);
            eventos.Add((local, () =>
            {
                var compra = new Compra
                {
                    ClienteId = clienteId,
                    Proveedor = c.Proveedor,
                    Fecha = AUtc(local),
                    NumeroComprobante = c.Remito
                };
                foreach (var (nombre, cantidad) in c.Items)
                {
                    var producto = P(nombre);
                    var costo = Redondear(producto.CostoActual * (decimal)(1.02 + azar.NextDouble() * 0.06), 10);
                    compra.Detalles.Add(new DetalleCompra
                    {
                        Producto = producto,
                        Cantidad = cantidad,
                        CostoUnitario = costo,
                        Subtotal = cantidad * costo
                    });
                    producto.StockActual += cantidad;
                    producto.CostoActual = costo;
                }
                compra.MontoTotal = compra.Detalles.Sum(d => d.Subtotal);
                db.Compras.Add(compra);

                if (c.Factura is not null)
                    facturasDeCompras[c.Dia] = CuentaCorrienteDemo.FacturarCompra(db, compra, c.Factura, local, AUtc);
            }));
        }

        // A mitad de período el comercio actualiza precios un 8% (las ventas anteriores conservan su precio)
        eventos.Add((hoyLocal.AddDays(-14).AddHours(7), () =>
        {
            foreach (var p in productos)
                p.PrecioVenta = Redondear(p.PrecioVenta * 1.08m, 50);
        }));

        // Ventas: cantidad por día según el día de la semana, hora según las franjas
        var medios = new[] { MedioPago.Efectivo, MedioPago.Efectivo, MedioPago.MercadoPago, MedioPago.MercadoPago,
                             MedioPago.TarjetaDebito, MedioPago.Transferencia, MedioPago.TarjetaCredito };
        var vendibles = productos.Zip(Catalogo).Where(x => x.Second.Popularidad > 0).ToArray();
        var pesoTotal = Enumerable.Range(0, Dias).Sum(d => PesoDia[DiaSemana(hoyLocal.AddDays(-d))]);

        for (var d = Dias - 1; d >= 0; d--)
        {
            var dia = hoyLocal.AddDays(-d);
            var esperado = VentasObjetivo * PesoDia[DiaSemana(dia)] / pesoTotal;
            var cantidadVentas = (int)Math.Floor(esperado + azar.NextDouble());

            for (var v = 0; v < cantidadVentas; v++)
            {
                var franja = Elegir(azar, Franjas, f => f.Peso);
                var local = dia.AddHours(franja.Desde).AddMinutes(azar.Next((franja.Hasta - franja.Desde) * 60));
                if (local > hoyLocal + (ahoraUtc + offset).TimeOfDay)
                    continue;   // nunca ventas en el futuro

                var items = new List<(Producto, decimal)>();
                var lineas = azar.Next(1, 5);
                for (var l = 0; l < lineas; l++)
                {
                    var producto = Elegir(azar, vendibles, x => x.Second.Popularidad).First;
                    if (items.All(i => i.Item1 != producto))
                        items.Add((producto, azar.Next(1, 4)));
                }

                var medio = medios[azar.Next(medios.Length)];
                eventos.Add((local, () => RegistrarVenta(db, clienteId, AUtc(local), medio, items)));
            }
        }

        foreach (var evento in eventos.OrderBy(e => e.Local))
            evento.Aplicar();

        // ---------- Cuenta corriente: ajustes, notas de crédito y órdenes de pago ----------
        CuentaCorrienteDemo.Generar(db, clienteId, hoyLocal, AUtc, norte, sur, centro, fletes, facturasDeCompras);

        // ---------- Gastos operativos del mes actual ----------
        var inicioMes = new DateTime(hoyLocal.Year, hoyLocal.Month, 1);
        var diasDelMes = (hoyLocal - inicioMes).Days;   // 0 si hoy es día 1
        var gastos = new (double Proporcion, string Descripcion, decimal Monto, CategoriaGasto Categoria, MedioPago Medio)[]
        {
            (0.00, "Alquiler del local",                 45000, CategoriaGasto.Alquiler,      MedioPago.Transferencia),
            (0.05, "Monotributo",                        18000, CategoriaGasto.Impuestos,     MedioPago.Transferencia),
            (0.15, "Sueldo repositor (1ª quincena)",     28000, CategoriaGasto.Sueldos,       MedioPago.Transferencia),
            (0.25, "Factura de luz",                     14500, CategoriaGasto.Luz,           MedioPago.MercadoPago),
            (0.30, "Internet y cable",                   11900, CategoriaGasto.Internet,      MedioPago.TarjetaDebito),
            (0.40, "Ingresos Brutos",                     7800, CategoriaGasto.Impuestos,     MedioPago.Transferencia),
            (0.50, "Factura de gas",                      5900, CategoriaGasto.Gas,           MedioPago.MercadoPago),
            (0.55, "Abono celular del negocio",           5500, CategoriaGasto.Telefonia,     MedioPago.TarjetaCredito),
            (0.65, "Arreglo de heladera",                 12000, CategoriaGasto.Mantenimiento, MedioPago.Efectivo),
            (0.75, "Honorarios contador",                 15000, CategoriaGasto.Servicios,     MedioPago.Transferencia),
            (0.85, "Factura de agua",                     3900, CategoriaGasto.Agua,          MedioPago.MercadoPago),
            (1.00, "Bolsas y artículos de limpieza",      3200, CategoriaGasto.Otros,         MedioPago.Efectivo)
        };
        foreach (var g in gastos)
        {
            var dia = inicioMes.AddDays(Math.Round(diasDelMes * g.Proporcion));
            db.Gastos.Add(new Gasto
            {
                ClienteId = clienteId,
                Fecha = AUtc(dia),   // los gastos se cargan por día (medianoche local)
                Descripcion = g.Descripcion,
                Monto = g.Monto,
                Categoria = g.Categoria,
                MedioPago = g.Medio
            });
        }
    }

    // ---------- auxiliares ----------

    /// <summary>Venta con precio y costo congelados del momento; solo vende lo que hay en stock.</summary>
    private static void RegistrarVenta(AppDbContext db, Guid clienteId, DateTime fechaUtc, MedioPago medio,
                                       IEnumerable<(Producto Producto, decimal Cantidad)> items)
    {
        var venta = new Venta { ClienteId = clienteId, Fecha = fechaUtc, MedioPago = medio };

        foreach (var (producto, pedida) in items)
        {
            var cantidad = Math.Min(pedida, producto.StockActual);
            if (cantidad <= 0) continue;

            venta.Detalles.Add(new DetalleVenta
            {
                Producto = producto,
                Cantidad = cantidad,
                PrecioUnitario = producto.PrecioVenta,
                CostoUnitario = producto.CostoActual,
                Subtotal = cantidad * producto.PrecioVenta
            });
            producto.StockActual -= cantidad;
        }

        if (venta.Detalles.Count == 0) return;
        venta.TotalVenta = venta.Detalles.Sum(d => d.Subtotal);
        db.Ventas.Add(venta);
    }

    private static int DiaSemana(DateTime fecha) => ((int)fecha.DayOfWeek + 6) % 7;   // 0 = lunes

    private static decimal Redondear(decimal valor, decimal multiplo) => Math.Round(valor / multiplo) * multiplo;

    private static T Elegir<T>(Random azar, IReadOnlyList<T> opciones, Func<T, double> peso)
    {
        var total = opciones.Sum(peso);
        var r = azar.NextDouble() * total;
        foreach (var o in opciones)
        {
            r -= peso(o);
            if (r <= 0) return o;
        }
        return opciones[^1];
    }
}
