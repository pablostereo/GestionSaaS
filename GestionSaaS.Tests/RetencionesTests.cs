using GestionSaaS.Entidades;
using GestionSaaS.Entidades.Datos;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Excepciones;

namespace GestionSaaS.Tests;

/// <summary>Ganancias (RG 830): acumulado mensual, mínimo no sujeto, escala, exclusiones; retenciones manuales.</summary>
public class RetencionesTests
{
    [Fact]
    public async Task Acumulado_mensual_retiene_cuando_se_supera_el_minimo_no_sujeto()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");                                // 78: MNS 224.000, 2%, mínimo 240

        var f1 = await e.Factura(prov, 150_000);                    // 181.500
        var op1 = await e.Pagar(prov, [(f1.Id, 181_500)]);
        var r1 = op1.Retenciones.Single();
        Assert.Equal(0, r1.Importe);                                // 150.000 < 224.000
        Assert.Null(r1.NumeroCertificado);
        Assert.Equal(150_000, r1.BasePago);                         // la base es sin IVA

        var f2 = await e.Factura(prov, 150_000);
        var op2 = await e.Pagar(prov, [(f2.Id, 181_500)]);
        var r2 = op2.Retenciones.Single();
        Assert.Equal(150_000, r2.BaseAcumuladaAnterior);
        Assert.Equal(1_520, r2.Importe);                            // (300.000 − 224.000) × 2%
        Assert.Equal(1, r2.NumeroCertificado);
        Assert.Equal(181_500 - 1_520, op2.TotalMedios);

        var acumulado = e.Acumulado(prov, "78")!;
        Assert.Equal(300_000, acumulado.BaseAcumulada);
        Assert.Equal(1_520, acumulado.RetenidoAcumulado);

        // Tercer pago: retiene sobre el total acumulado menos lo ya retenido
        var f3 = await e.Factura(prov, 50_000);
        var op3 = await e.Pagar(prov, [(f3.Id, 60_500)]);
        Assert.Equal(1_000, op3.Retenciones.Single().Importe);      // (350.000 − 224.000) × 2% − 1.520
    }

    [Fact]
    public async Task No_retiene_si_no_llega_al_minimo_de_retencion()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");
        var f = await e.Factura(prov, 230_000);                     // (230.000 − 224.000) × 2% = 120 < 240
        var op = await e.Pagar(prov, [(f.Id, f.Total)]);
        Assert.Equal(0, op.TotalRetenciones);
        Assert.Equal(230_000, e.Acumulado(prov, "78")!.BaseAcumulada);
    }

    [Fact]
    public async Task Escala_de_honorarios()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("Estudio", conceptoCodigo: "116");  // MNS 160.000, escala
        var f = await e.Factura(prov, 200_000);
        var op = await e.Pagar(prov, [(f.Id, f.Total)]);
        Assert.Equal(4_800, op.Retenciones.Single().Importe);       // sujeto 40.000 → 3.280 + 8.000 × 19%
    }

    [Fact]
    public async Task No_inscripto_sin_minimo_no_sujeto_y_alicuota_mayor()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", inscripto: false);              // 78 no inscripto: 10%
        var f = await e.Factura(prov, 100_000);
        var op = await e.Pagar(prov, [(f.Id, f.Total)]);
        Assert.Equal(10_000, op.Retenciones.Single().Importe);
    }

    [Fact]
    public async Task Exclusion_parcial_reduce_la_retencion()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");
        using (var db = e.Contexto())
        {
            var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
            db.ExclusionesRetencion.Add(new ExclusionRetencion { ClienteId = e.Cliente.ClienteId, ProveedorId = prov,
                Impuesto = ImpuestoRetencion.Ganancias, Porcentaje = 50, VigenciaDesde = hoy.AddDays(-10), VigenciaHasta = hoy.AddDays(10) });
            db.SaveChanges();
        }
        var f = await e.Factura(prov, 324_000);
        var op = await e.Pagar(prov, [(f.Id, f.Total)]);
        Assert.Equal(1_000, op.Retenciones.Single().Importe);       // 100.000 × 2% × 50%
        Assert.Equal(50, op.Retenciones.Single().PorcentajeExclusion);
    }

    [Fact]
    public async Task A_monotributistas_no_se_les_retiene()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("Mono", condicion: CondicionIva.Monotributo);
        var f = await e.Factura(prov, 500_000);
        var op = await e.Pagar(prov, [(f.Id, f.Total)]);
        Assert.Empty(op.Retenciones);
        Assert.Null(e.Acumulado(prov, "78"));
    }

    [Fact]
    public async Task Anticipo_usa_base_conservadora_del_importe_completo()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");
        var op = await e.Pagar(prov, [], anticipo: 300_000);
        var r = op.Retenciones.Single();
        Assert.Equal(300_000, r.BasePago);
        Assert.Equal(1_520, r.Importe);
        Assert.Equal(300_000, op.Saldo);                            // anticipo completo a favor (medios + retención)
    }

    [Fact]
    public async Task Lo_cancelado_con_nota_de_credito_no_suma_a_la_base()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P");
        var f = await e.Factura(prov, 300_000);                     // 363.000
        var nc = await e.Factura(prov, 50_000, TipoComprobanteProveedor.NotaCredito);   // 60.500
        var op = await e.Pagar(prov, [(f.Id, 363_000)], creditos: [new CreditoAplicadoDto(nc.Id, null, 60_500)]);
        Assert.Equal(250_000, op.Retenciones.Single().BasePago);
        Assert.Equal(520, op.Retenciones.Single().Importe);         // (250.000 − 224.000) × 2%
    }

    [Fact]
    public async Task Retencion_manual_de_iibb_y_ganancias_manual_rechazada()
    {
        using var e = new Escenario();
        var prov = e.Proveedor("P", conceptoCodigo: null);
        var f = await e.Factura(prov, 100_000);
        var iibb = e.ConceptoId("IIBB");

        var op = await e.Pagar(prov, [(f.Id, 121_000)], manuales: [new RetencionManualDto(iibb, 100_000, 2.5m, 2_500)]);
        Assert.Equal(2_500, op.TotalRetenciones);
        Assert.Equal(118_500, op.TotalMedios);
        Assert.Equal(1, op.Retenciones.Single().NumeroCertificado);

        var f2 = await e.Factura(prov, 100_000);
        var ganancias = e.ConceptoId(ConceptosRetencionIniciales.CodigoBienesMuebles);
        var ex = await Assert.ThrowsAsync<NegocioException>(() =>
            e.Pagar(prov, [(f2.Id, 121_000)], manuales: [new RetencionManualDto(ganancias, 100_000, 2, 2_000)]));
        Assert.Contains("automáticamente", ex.Message);
    }

    [Theory]
    [InlineData(true, 100_000, 0, 0, 0, 0)]          // bajo el mínimo no sujeto
    [InlineData(true, 100_000, 200_000, 0, 0, 1_520)]
    [InlineData(true, 100_000, 200_000, 1_000, 0, 520)]
    [InlineData(true, 324_000, 0, 0, 100, 0)]        // exclusión total
    [InlineData(false, 1_000, 0, 0, 0, 0)]           // no inscripto: 100 < mínimo de retención 240
    public void Formula_de_ganancias(bool inscripto, decimal basePago, decimal anterior, decimal retenido, decimal exclusion, decimal esperado)
    {
        var concepto = ConceptosRetencionIniciales.Crear(Guid.NewGuid()).Single(c => c.Codigo == "78");
        Assert.Equal(esperado, concepto.CalcularGanancias(inscripto, basePago, anterior, retenido, exclusion));
    }
}
