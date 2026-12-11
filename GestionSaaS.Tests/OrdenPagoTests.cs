using GestionSaaS.Entidades.Datos;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Excepciones;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Tests;

/// <summary>Imputación parcial/total, NC, anticipos y anulación de órdenes de pago.</summary>
public class OrdenPagoTests
{
    [Fact]
    public async Task Imputacion_parcial_y_luego_total()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("Sin Ganancias", conceptoCodigo: null);
        var factura = await e.Factura(prov, 100_000);              // total 121.000

        var op1 = await e.Pagar(prov, [(factura.Id, 50_000)]);
        var parcial = await e.Comprobante(factura.Id);
        Assert.Equal(71_000, parcial.Saldo);
        Assert.Equal(EstadoComprobante.Parcial, parcial.Estado);
        Assert.Equal(1, op1.Numero);
        Assert.Equal(0, op1.Saldo);

        var op2 = await e.Pagar(prov, [(factura.Id, 71_000)]);
        var cancelada = await e.Comprobante(factura.Id);
        Assert.Equal(0, cancelada.Saldo);
        Assert.Equal(EstadoComprobante.Cancelado, cancelada.Estado);
        Assert.Equal(2, op2.Numero);
        Assert.Equal(2, cancelada.Imputaciones.Count);
    }

    [Fact]
    public async Task No_se_puede_pagar_mas_que_el_saldo()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var factura = await e.Factura(prov, 1_000);                // 1.210

        var ex = await Assert.ThrowsAsync<NegocioException>(() => e.Pagar(prov, [(factura.Id, 1_210.01m)]));
        Assert.Contains("saldo", ex.Message);
    }

    [Fact]
    public async Task Anticipo_queda_como_saldo_y_se_aplica_a_una_factura_posterior()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);

        var anticipo = await e.Pagar(prov, [], anticipo: 30_000);
        Assert.Equal(30_000, anticipo.Saldo);
        Assert.Equal(30_000, anticipo.Total);

        var factura = await e.Factura(prov, 40_000);               // 48.400
        var op = await e.Pagar(prov, [(factura.Id, 48_400)],
                               creditos: [new CreditoAplicadoDto(null, anticipo.Id, 30_000)]);

        Assert.Equal(18_400, op.Total);                           // la orden nueva solo paga la diferencia
        Assert.Equal(0, (await e.Comprobante(factura.Id)).Saldo);
        Assert.Equal(0, (await e.Servicios().Ordenes.ObtenerAsync(anticipo.Id)).Saldo);

        var saldo = (await e.Servicios().CuentaCorriente.SaldosAsync()).Single(s => s.ProveedorId == prov);
        Assert.Equal(0, saldo.Saldo);
    }

    [Fact]
    public async Task Nota_de_credito_se_aplica_primero_y_la_orden_paga_el_resto()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var factura = await e.Factura(prov, 100_000);              // 121.000
        var nc = await e.Factura(prov, 10_000, TipoComprobanteProveedor.NotaCredito);   // 12.100

        var op = await e.Pagar(prov, [(factura.Id, 121_000)], creditos: [new CreditoAplicadoDto(nc.Id, null, 12_100)]);

        Assert.Equal(108_900, op.Total);
        Assert.Equal(0, (await e.Comprobante(factura.Id)).Saldo);
        Assert.Equal(EstadoComprobante.Cancelado, (await e.Comprobante(nc.Id)).Estado);
    }

    [Fact]
    public async Task Aplicar_creditos_sin_orden_y_desaplicar()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var factura = await e.Factura(prov, 100_000);
        var nc = await e.Factura(prov, 10_000, TipoComprobanteProveedor.NotaCredito);

        var s = e.Servicios();
        var resultado = await s.Comprobantes.AplicarCreditosAsync(new AplicarCreditosDto(prov, null,
            [new ImputacionCrearDto(factura.Id, 12_100)], [new CreditoAplicadoDto(nc.Id, null, 12_100)]));
        Assert.Equal(108_900, resultado.Single().Saldo);

        await e.Servicios().Comprobantes.DesaplicarCreditoAsync(resultado.Single().Imputaciones.Single().Id);
        Assert.Equal(121_000, (await e.Comprobante(factura.Id)).Saldo);
        Assert.Equal(12_100, (await e.Comprobante(nc.Id)).Saldo);
    }

    [Fact]
    public async Task Los_medios_deben_sumar_el_neto_a_pagar()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var factura = await e.Factura(prov, 1_000);

        var dto = new OrdenPagoCrearDto(prov, null, [new ImputacionCrearDto(factura.Id, 1_210)], null, 0,
            [new MedioPagoCrearDto(MedioPagoProveedor.Efectivo, 1_000, null, null, null, null, null)], null, null);
        var ex = await Assert.ThrowsAsync<NegocioException>(() => e.Servicios().Ordenes.EmitirAsync(dto));
        Assert.Contains("neto a pagar", ex.Message);
    }

    [Fact]
    public async Task Previsualizar_no_guarda_nada()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");
        var factura = await e.Factura(prov, 300_000);

        var previa = await e.Servicios().Ordenes.PrevisualizarAsync(new OrdenPagoCrearDto(prov, null,
            [new ImputacionCrearDto(factura.Id, factura.Total)], null, 0, null, null, null));
        Assert.True(previa.TotalRetenciones > 0);

        Assert.Equal(factura.Total, (await e.Comprobante(factura.Id)).Saldo);
        Assert.Empty(await e.Servicios().Ordenes.ListarAsync(null, null, null));
        Assert.Null(e.Acumulado(prov, "78"));
    }

    [Fact]
    public async Task Anular_orden_revierte_saldos_acumulado_y_deja_el_certificado_anulado()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");                                // bienes: MNS 224.000, 2%
        var factura = await e.Factura(prov, 300_000);               // 363.000
        var op = await e.Pagar(prov, [(factura.Id, 363_000)]);
        var retencion = op.Retenciones.Single();
        Assert.Equal(1_520, retencion.Importe);                     // (300.000 − 224.000) × 2%

        var anulada = await e.Servicios().Ordenes.AnularAsync(op.Id, new AnulacionDto("Error de carga", op.RowVersion));

        Assert.True(anulada.Anulada);
        Assert.Empty(anulada.Imputaciones);
        Assert.Equal(363_000, (await e.Comprobante(factura.Id)).Saldo);
        var acumulado = e.Acumulado(prov, "78")!;
        Assert.Equal(0, acumulado.BaseAcumulada);
        Assert.Equal(0, acumulado.RetenidoAcumulado);
        var certificado = await e.Servicios().Ordenes.CertificadoAsync(retencion.Id);
        Assert.True(certificado.Anulado);
        Assert.Equal(1, certificado.NumeroCertificado);

        // Se vuelve a pagar: misma retención, certificado nuevo (los anulados no se reutilizan)
        var op2 = await e.Pagar(prov, [(factura.Id, 363_000)]);
        Assert.Equal(1_520, op2.Retenciones.Single().Importe);
        Assert.Equal(2, op2.Retenciones.Single().NumeroCertificado);
        Assert.Equal(2, op2.Numero);

        var ex = await Assert.ThrowsAsync<NegocioException>(() => e.Servicios().Ordenes.AnularAsync(op.Id, new AnulacionDto("otra vez", null)));
        Assert.Contains("ya está anulada", ex.Message);
    }

    [Fact]
    public async Task Anular_un_anticipo_ya_aplicado_reabre_la_factura()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var anticipo = await e.Pagar(prov, [], anticipo: 10_000);
        var factura = await e.Factura(prov, 10_000);                // 12.100
        await e.Pagar(prov, [(factura.Id, 12_100)], creditos: [new CreditoAplicadoDto(null, anticipo.Id, 10_000)]);
        Assert.Equal(0, (await e.Comprobante(factura.Id)).Saldo);

        await e.Servicios().Ordenes.AnularAsync(anticipo.Id, new AnulacionDto("Transferencia rechazada", null));

        Assert.Equal(10_000, (await e.Comprobante(factura.Id)).Saldo);
        var saldo = (await e.Servicios().CuentaCorriente.SaldosAsync()).Single(s => s.ProveedorId == prov);
        Assert.Equal(10_000, saldo.Saldo);
    }

    [Fact]
    public async Task Numeracion_correlativa_por_comercio()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        await e.Pagar(prov, [], anticipo: 100);
        await e.Pagar(prov, [], anticipo: 100);

        using var otro = new Escenario();                            // otro comercio arranca en 1
        var provOtro = otro.Proveedor("P", conceptoCodigo: null);
        Assert.Equal(1, (await otro.Pagar(provOtro, [], anticipo: 100)).Numero);
        Assert.Equal(3, (await e.Pagar(prov, [], anticipo: 100)).Numero);
    }
}
