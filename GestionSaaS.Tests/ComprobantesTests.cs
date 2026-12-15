using GestionSaaS.Entidades;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Excepciones;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Tests;

/// <summary>Alta de comprobantes, duplicados, concurrencia, anulación y regla de IVA en compras.</summary>
public class ComprobantesTests
{
    [Fact]
    public async Task Comprobante_duplicado_se_rechaza_aunque_este_anulado()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");
        ComprobanteCrearDto Dto(TipoComprobanteProveedor tipo = TipoComprobanteProveedor.Factura) => new(
            prov, tipo, LetraComprobante.A, 3, 12841, DateTime.UtcNow, null, null, 0, 0,
            [new ComprobanteIvaDto(AlicuotaIva.Veintiuno, 1_000, null)], null, null, null);

        var primera = await e.Servicios().Comprobantes.CrearAsync(Dto());
        var ex = await Assert.ThrowsAsync<ConflictoException>(() => e.Servicios().Comprobantes.CrearAsync(Dto()));
        Assert.Contains("Ya está cargado", ex.Message);

        await e.Servicios().Comprobantes.AnularAsync(primera.Id, new AnulacionDto("mal cargada", primera.RowVersion));
        ex = await Assert.ThrowsAsync<ConflictoException>(() => e.Servicios().Comprobantes.CrearAsync(Dto()));
        Assert.Contains("anulado", ex.Message);

        // Mismo número pero ND: es otro comprobante
        await e.Servicios().Comprobantes.CrearAsync(Dto(TipoComprobanteProveedor.NotaDebito));
    }

    [Fact]
    public async Task El_indice_unico_frena_duplicados_que_saltean_la_validacion()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");
        using var db = e.Contexto();
        for (var i = 0; i < 2; i++)
            db.ComprobantesProveedor.Add(new ComprobanteProveedor { ClienteId = e.Cliente.ClienteId, ProveedorId = prov,
                Tipo = TipoComprobanteProveedor.Factura, Letra = LetraComprobante.A, PuntoVenta = 1, Numero = 5, Total = 1, Saldo = 1 });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.True(ErroresBaseDatos.EsDuplicado(ex));
    }

    [Fact]
    public async Task Dos_pagos_simultaneos_de_la_misma_factura_no_dejan_saldo_negativo()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var factura = await e.Factura(prov, 100_000);               // 121.000

        // El "usuario A" ya leyó la factura (saldo 121.000)...
        var a = e.Servicios();
        await a.Db.ComprobantesProveedor.FindAsync(factura.Id);

        // ...el "usuario B" la paga completa...
        await e.Pagar(prov, [(factura.Id, 121_000)]);

        // ...y A intenta pagarla con su versión vieja: falla por RowVersion
        var dto = new OrdenPagoCrearDto(prov, null, [new ImputacionCrearDto(factura.Id, 100_000)], null, 0,
            [new MedioPagoCrearDto(MedioPagoProveedor.Efectivo, 100_000, null, null, null, null, null)], null, null);
        var ex = await Assert.ThrowsAsync<ConflictoException>(() => a.Ordenes.EmitirAsync(dto));
        Assert.Contains("al mismo tiempo", ex.Message);
        Assert.Equal(0, (await e.Comprobante(factura.Id)).Saldo);
    }

    [Fact]
    public async Task Anular_con_version_vieja_falla()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var factura = await e.Factura(prov, 1_000);
        var versionVieja = factura.RowVersion;

        await e.Pagar(prov, [(factura.Id, 500)]);                   // cambia el saldo y la versión
        var op = (await e.Servicios().Ordenes.ListarAsync(prov, null, null)).Single();
        await e.Servicios().Ordenes.AnularAsync(op.Id, new AnulacionDto("x", op.RowVersion));

        var ex = await Assert.ThrowsAsync<ConflictoException>(() =>
            e.Servicios().Comprobantes.AnularAsync(factura.Id, new AnulacionDto("error", versionVieja)));
        Assert.Contains("al mismo tiempo", ex.Message);
    }

    [Fact]
    public async Task No_se_anula_un_comprobante_con_imputaciones()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var factura = await e.Factura(prov, 1_000);
        await e.Pagar(prov, [(factura.Id, 100)]);

        var ex = await Assert.ThrowsAsync<NegocioException>(() =>
            e.Servicios().Comprobantes.AnularAsync(factura.Id, new AnulacionDto("error", null)));
        Assert.Contains("imputaciones", ex.Message);
    }

    [Fact]
    public async Task Ajustes_internos_se_numeran_solos_y_van_a_la_cuenta_corriente()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        ComprobanteCrearDto Ajuste(TipoComprobanteProveedor tipo, decimal importe) =>
            new(prov, tipo, LetraComprobante.A, 9, 9, DateTime.UtcNow.AddMinutes(-1), null, null, importe, 0, null, null, null, "Saldo inicial");

        var d1 = await e.Servicios().Comprobantes.CrearAsync(Ajuste(TipoComprobanteProveedor.DebitoInterno, 50_000));
        var d2 = await e.Servicios().Comprobantes.CrearAsync(Ajuste(TipoComprobanteProveedor.DebitoInterno, 10_000));
        await e.Servicios().Comprobantes.CrearAsync(Ajuste(TipoComprobanteProveedor.CreditoInterno, 5_000));
        Assert.Equal("X-0000-00000001", d1.NumeroCompleto);
        Assert.Equal("X-0000-00000002", d2.NumeroCompleto);

        var cc = await e.Servicios().CuentaCorriente.ObtenerAsync(prov, null, null);
        Assert.Equal(55_000, cc.SaldoFinal);
        Assert.Equal([50_000m, 60_000m, 55_000m], cc.Movimientos.Select(m => m.Saldo));
    }

    [Fact]
    public async Task Comprobante_de_otro_comercio_no_existe()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var factura = await e.Factura(prov, 1_000);

        var original = e.Cliente.ClienteId;
        using (var db = e.Contexto())
        {
            var otro = new Cliente { NombreComercio = "Otro", Email = "otro@test.local" };
            db.Clientes.Add(otro);
            db.SaveChanges();
            e.Cliente.ClienteId = otro.Id;
        }
        await Assert.ThrowsAsync<NoEncontradoException>(() => e.Servicios().Comprobantes.ObtenerAsync(factura.Id));
        e.Cliente.ClienteId = original;
    }

    // ---------- Compras: regla de IVA según la condición del comercio ----------

    [Theory]
    [InlineData(CondicionIva.ResponsableInscripto, 100_000, 100_000, 21_000, 121_000)]   // costo neto: el IVA se suma
    [InlineData(CondicionIva.Monotributo,          121_000, 100_000, 21_000, 121_000)]   // costo con IVA: se desglosa
    public async Task Compra_con_factura_en_la_misma_transaccion(CondicionIva comercio, decimal costo,
                                                                 decimal neto, decimal iva, decimal total)
    {
        using var e = new Escenario(comercio);
        var prov = e.Proveedor("P");
        var s = e.Servicios();

        Assert.Equal(comercio != CondicionIva.ResponsableInscripto, await s.Compras.CostoIncluyeIvaAsync());
        var compra = await s.Compras.RegistrarAsync(new CompraCrearDto(prov, [new CompraItemCrearDto(e.ProductoId, 10, costo / 10)],
            "R-0001-00000001", null, null, new FacturaDeCompraDto(LetraComprobante.A, 3, 777, null, null, null, null, null)));

        Assert.Equal("A-0003-00000777", compra.Factura);
        var factura = await e.Comprobante(compra.FacturaId!.Value);
        Assert.Equal(neto, factura.NetoGravado);
        Assert.Equal(iva, factura.TotalIva);
        Assert.Equal(total, factura.Total);
        Assert.Equal(total, factura.Saldo);

        using var db = e.Contexto();
        var producto = db.Productos.Single();
        Assert.Equal(20, producto.StockActual);                     // el stock lo suma solo la compra, una vez
        Assert.Equal(costo / 10, producto.CostoActual);
    }

    [Fact]
    public async Task Facturar_compra_existente_una_sola_vez()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");
        var compra = await e.Servicios().Compras.RegistrarAsync(
            new CompraCrearDto(prov, [new CompraItemCrearDto(e.ProductoId, 2, 1_000)], null, null, null));
        Assert.Single(await e.Servicios().Compras.ListarAsync(null, null, null, default, sinFacturar: true));

        var factura = await e.Servicios().Comprobantes.FacturarCompraAsync(compra.Id,
            new FacturaDeCompraDto(LetraComprobante.C, 2, 50, null, DateTime.UtcNow.AddDays(30), null, null, null));
        Assert.Equal(2_000, factura.NoGravado);                     // C no discrimina IVA
        Assert.Empty(await e.Servicios().Compras.ListarAsync(null, null, null, default, sinFacturar: true));

        var ex = await Assert.ThrowsAsync<NegocioException>(() => e.Servicios().Comprobantes.FacturarCompraAsync(compra.Id,
            new FacturaDeCompraDto(LetraComprobante.C, 2, 51, null, null, null, null, null)));
        Assert.Contains("ya está facturada", ex.Message);

        // Anular la factura libera la compra para cargar la correcta
        await e.Servicios().Comprobantes.AnularAsync(factura.Id, new AnulacionDto("número equivocado", null));
        Assert.Single(await e.Servicios().Compras.ListarAsync(null, null, null, default, sinFacturar: true));
    }

    [Fact]
    public async Task Factura_duplicada_en_compra_nueva_no_registra_la_compra_ni_el_stock()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");
        var factura = new FacturaDeCompraDto(LetraComprobante.A, 1, 1, null, null, null, null, null);
        await e.Servicios().Compras.RegistrarAsync(new CompraCrearDto(prov, [new CompraItemCrearDto(e.ProductoId, 1, 100)], null, null, null, factura));

        await Assert.ThrowsAsync<ConflictoException>(() => e.Servicios().Compras.RegistrarAsync(
            new CompraCrearDto(prov, [new CompraItemCrearDto(e.ProductoId, 5, 100)], null, null, null, factura)));

        using var db = e.Contexto();
        Assert.Equal(1, db.Compras.Count());
        Assert.Equal(11, db.Productos.Single().StockActual);
    }
}
