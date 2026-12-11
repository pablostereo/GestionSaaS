using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Entidades.Datos;

/// <summary>
/// Movimientos demo de cuenta corriente de proveedores, coherentes con las compras del historial:
/// cada compra facturada tiene su factura (sin volver a tocar stock), más un saldo inicial,
/// una nota de crédito aplicada, un flete sin compra, órdenes de pago con retención de Ganancias,
/// un anticipo y una orden anulada. Usa las mismas reglas de las entidades que usará Negocio.
/// </summary>
internal static class CuentaCorrienteDemo
{
    /// <summary>
    /// Factura de mercadería de una compra. El comercio demo es monotributista: el costo de la compra
    /// incluye el IVA, así que el total de la factura es el total de la compra.
    /// </summary>
    public static ComprobanteProveedor FacturarCompra(AppDbContext db, Compra compra, string numero, DateTime local, Func<DateTime, DateTime> aUtc)
    {
        var (letra, puntoVenta, nro) = Partir(numero);
        var factura = Nuevo(compra.ClienteId, compra.Proveedor, TipoComprobanteProveedor.Factura, letra, puntoVenta, nro,
                            aUtc(local), vencimientoDias: compra.Proveedor.Nombre == "Mayorista Sur" ? 15 : 30);
        factura.Compra = compra;
        Importes(factura, compra.MontoTotal);
        db.ComprobantesProveedor.Add(factura);
        return factura;
    }

    public static void Generar(AppDbContext db, Guid clienteId, DateTime hoyLocal, Func<DateTime, DateTime> aUtc,
                               Proveedor norte, Proveedor sur, Proveedor centro, Proveedor fletes,
                               IReadOnlyDictionary<int, ComprobanteProveedor> facturas)
    {
        DateTime Dia(int dias, double hora = 0) => aUtc(hoyLocal.AddDays(dias).AddHours(hora));

        // ---------- Comprobantes sin compra ----------

        // Saldo inicial con Distribuidora Norte (deuda anterior al sistema): débito interno, no fiscal
        var saldoInicial = Nuevo(clienteId, norte, TipoComprobanteProveedor.DebitoInterno, LetraComprobante.X, 0, 1, Dia(-30));
        saldoInicial.NoGravado = 350_000;
        saldoInicial.Observaciones = "Saldo inicial de cuenta corriente";
        saldoInicial.CalcularTotales();

        // Flete de Transportes Rápidos: servicio (no toca stock), con percepción de IIBB
        var flete = Nuevo(clienteId, fletes, TipoComprobanteProveedor.Factura, LetraComprobante.A, 2, 1532, Dia(-9, 15), vencimientoDias: 10);
        flete.Alicuotas.Add(new ComprobanteProveedorIva { Alicuota = AlicuotaIva.Veintiuno, BaseImponible = 85_000, Importe = 17_850 });
        flete.Tributos.Add(new ComprobanteProveedorTributo
        {
            Tipo = TipoTributo.PercepcionIngresosBrutos, Jurisdiccion = "Buenos Aires", BaseImponible = 85_000, Alicuota = 3, Importe = 2_550
        });
        flete.Observaciones = "Flete y descarga de mercadería";
        flete.CalcularTotales();

        // NC de Mayorista Sur: bonificación del 5% sobre su primera factura, aplicada a esa factura
        var facturaSur = facturas[-23];
        var nc = Nuevo(clienteId, sur, TipoComprobanteProveedor.NotaCredito, LetraComprobante.A, 11, 312, Dia(-21, 11));
        Importes(nc, Math.Round(facturaSur.Total * 0.05m, 2));
        nc.Observaciones = "Bonificación comercial 5%";

        db.ComprobantesProveedor.AddRange(saldoInicial, flete, nc);
        db.ImputacionesProveedor.Add(ImputacionProveedor.ConComprobanteCredito(nc, facturaSur, nc.Total, nc.FechaEmision));

        // Certificado de exclusión parcial de Ganancias presentado por Mayorista Sur
        var hoy = DateOnly.FromDateTime(hoyLocal);
        sur.Exclusiones.Add(new ExclusionRetencion
        {
            ClienteId = clienteId, Impuesto = ImpuestoRetencion.Ganancias, Porcentaje = 50,
            VigenciaDesde = hoy.AddDays(-60), VigenciaHasta = hoy.AddDays(120), NumeroCertificado = "EX-2026-004518"
        });

        // ---------- Órdenes de pago ----------
        var pagos = new Pagos(db, clienteId);

        // Paga el saldo inicial (supera el mínimo no sujeto: tiene retención de Ganancias)
        pagos.Emitir(norte, Dia(-25, 10), [(saldoInicial, saldoInicial.Saldo)],
            resto => [Transferencia(resto, "Op. 0045871236")]);

        // Paga la factura de Sur neta de la NC, con eCheq a 30 días
        pagos.Emitir(sur, Dia(-20, 12), [(facturaSur, facturaSur.Saldo)],
            resto => [new OrdenPagoMedio { Medio = MedioPagoProveedor.ECheq, Importe = resto, Banco = "Banco Nación",
                                           NumeroCheque = "ECHQ-7741023", FechaEmisionCheque = Dia(-20), FechaPagoCheque = Dia(10) }]);

        // Paga la primera factura de Norte: parte en efectivo, el resto por transferencia
        var facturaNorte = facturas[-28];
        pagos.Emitir(norte, Dia(-10, 16), [(facturaNorte, facturaNorte.Saldo)],
            resto => [new OrdenPagoMedio { Medio = MedioPagoProveedor.Efectivo, Importe = 50_000 }, Transferencia(resto - 50_000, "Op. 0046002210")]);

        // Orden anulada: cheque mal emitido. Al anular se deshicieron sus imputaciones (queda sin imputar)
        var anulada = pagos.Emitir(sur, Dia(-5, 11), [],
            resto => [new OrdenPagoMedio { Medio = MedioPagoProveedor.Cheque, Importe = 30_000, Banco = "Banco Provincia",
                                           NumeroCheque = "00012877", FechaEmisionCheque = Dia(-5), FechaPagoCheque = Dia(-5) }],
            anticipo: 30_000, sinRetenciones: true);
        anulada.FechaAnulacion = Dia(-5, 12);
        anulada.MotivoAnulacion = "Cheque emitido con fecha errónea";

        // Paga la factura C de Insumos del Centro (monotributista: sin retención) y deja un anticipo
        var facturaCentro = facturas[-17];
        pagos.Emitir(centro, Dia(-2, 10), [(facturaCentro, facturaCentro.Saldo)],
            resto => [Transferencia(resto, "Op. 0046210087")], anticipo: 20_000);

        // Paga el flete (servicios: mínimo no sujeto más bajo, tiene retención)
        pagos.Emitir(fletes, Dia(-1, 17), [(flete, flete.Saldo)],
            resto => [Transferencia(resto, "Op. 0046255301")]);

        // Quedan pendientes: Norte factura del día -12 (y la compra del día -3 sin facturar), Sur factura del día -7
    }

    // ---------- auxiliares ----------

    /// <summary>Arma órdenes de pago con numeración correlativa y acumulados mensuales en memoria.</summary>
    private sealed class Pagos(AppDbContext db, Guid clienteId)
    {
        private int numeroOrden;
        private int numeroCertificado;
        private readonly Dictionary<(Proveedor, ConceptoRetencion, int), AcumuladoRetencionMensual> acumulados = new();

        public OrdenPago Emitir(Proveedor proveedor, DateTime fecha, (ComprobanteProveedor Comprobante, decimal Importe)[] imputar,
                                Func<decimal, OrdenPagoMedio[]> medios, decimal anticipo = 0, bool sinRetenciones = false)
        {
            var orden = new OrdenPago { ClienteId = clienteId, Numero = ++numeroOrden, Proveedor = proveedor, Fecha = fecha };

            if (!sinRetenciones)
            {
                var conceptos = imputar.Select(i => ((ComprobanteProveedor?)i.Comprobante, i.Importe)).ToList();
                if (anticipo > 0) conceptos.Add((null, anticipo));
                foreach (var r in orden.AplicarRetencionesGanancias(conceptos, Acumulado).Where(r => r.Importe > 0))
                    r.NumeroCertificado = ++numeroCertificado;
            }

            var aCancelar = imputar.Sum(i => i.Importe) + anticipo;
            foreach (var m in medios(aCancelar - orden.Retenciones.Sum(r => r.Importe)))
                orden.Medios.Add(m);
            orden.CalcularTotales();
            if (orden.Total != aCancelar)
                throw new InvalidOperationException($"Orden demo {orden.Numero}: los medios no cubren lo que se cancela.");

            foreach (var (comprobante, importe) in imputar)
                ImputacionProveedor.ConOrdenPago(orden, comprobante, importe, fecha);

            db.OrdenesPago.Add(orden);
            return orden;

            AcumuladoRetencionMensual Acumulado(ConceptoRetencion concepto, int periodo)
            {
                if (!acumulados.TryGetValue((proveedor, concepto, periodo), out var acumulado))
                {
                    acumulado = new AcumuladoRetencionMensual { ClienteId = clienteId, Proveedor = proveedor, Concepto = concepto, Periodo = periodo };
                    acumulados[(proveedor, concepto, periodo)] = acumulado;
                    db.AcumuladosRetencion.Add(acumulado);
                }
                return acumulado;
            }
        }
    }

    private static OrdenPagoMedio Transferencia(decimal importe, string referencia) =>
        new() { Medio = MedioPagoProveedor.Transferencia, Importe = importe, Referencia = referencia };

    private static ComprobanteProveedor Nuevo(Guid clienteId, Proveedor proveedor, TipoComprobanteProveedor tipo, LetraComprobante letra,
                                              int puntoVenta, long numero, DateTime fechaUtc, int? vencimientoDias = null) => new()
    {
        ClienteId = clienteId,
        Proveedor = proveedor,
        Tipo = tipo,
        Letra = letra,
        PuntoVenta = puntoVenta,
        Numero = numero,
        FechaEmision = fechaUtc,
        FechaContable = fechaUtc,
        FechaVencimiento = vencimientoDias is null ? null : fechaUtc.AddDays(vencimientoDias.Value)
    };

    /// <summary>Desglosa un total con IVA incluido: letra A con IVA 21% discriminado; letra C todo no gravado.</summary>
    private static void Importes(ComprobanteProveedor comprobante, decimal total)
    {
        if (comprobante.Letra == LetraComprobante.C)
            comprobante.NoGravado = total;
        else
        {
            var neto = Math.Round(total / 1.21m, 2);
            comprobante.Alicuotas.Add(new ComprobanteProveedorIva { Alicuota = AlicuotaIva.Veintiuno, BaseImponible = neto, Importe = total - neto });
        }
        comprobante.CalcularTotales();
    }

    /// <summary>"A-0003-00012841" → (A, 3, 12841).</summary>
    private static (LetraComprobante Letra, int PuntoVenta, long Numero) Partir(string numero)
    {
        var partes = numero.Split('-');
        return (Enum.Parse<LetraComprobante>(partes[0]), int.Parse(partes[1]), long.Parse(partes[2]));
    }
}
