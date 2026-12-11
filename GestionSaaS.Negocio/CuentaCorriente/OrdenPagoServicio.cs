using GestionSaaS.Entidades;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Datos;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Excepciones;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Negocio.CuentaCorriente;

/// <summary>
/// Órdenes de pago: imputan comprobantes, aplican NC y anticipos, calculan Ganancias (acumulado mensual,
/// mínimo no sujeto, escala, exclusiones), registran retenciones manuales y medios, y numeran OP y certificados.
/// Se anulan sin borrar historial.
/// </summary>
public class OrdenPagoServicio(AppDbContext db, IClienteActual clienteActual)
    : CuentaCorrienteServicioBase(db, clienteActual)
{
    /// <summary>Calcula retenciones y neto a pagar sin guardar nada (para armar los medios en pantalla).</summary>
    public async Task<PrevisualizacionOrdenPagoDto> PrevisualizarAsync(OrdenPagoCrearDto dto, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        try
        {
            return (await ArmarAsync(dto, emitir: false, ct)).Previsualizacion;
        }
        finally
        {
            Db.ChangeTracker.Clear();   // descarta saldos e imputaciones armados en memoria
        }
    }

    public async Task<OrdenPagoDto> EmitirAsync(OrdenPagoCrearDto dto, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var (orden, _) = await ArmarAsync(dto, emitir: true, ct);

        // Numeración correlativa por comercio (el índice único frena dos emisiones simultáneas)
        orden.Numero = (await Db.OrdenesPago.MaxAsync(o => (int?)o.Numero, ct) ?? 0) + 1;
        var certificado = await Db.OrdenesPagoRetenciones.MaxAsync(r => r.NumeroCertificado, ct) ?? 0;
        foreach (var retencion in orden.Retenciones.Where(r => r.Importe > 0))
            retencion.NumeroCertificado = ++certificado;

        await GuardarAsync(ct);
        return await ObtenerAsync(orden.Id, ct);
    }

    /// <summary>
    /// Anula: deshace todas sus imputaciones (vuelven los saldos, también lo aplicado de su anticipo),
    /// descuenta su base y retención del acumulado mensual de Ganancias. La orden y sus certificados quedan
    /// registrados como anulados. Las NC y anticipos anteriores aplicados al emitirla siguen aplicados.
    /// </summary>
    public async Task<OrdenPagoDto> AnularAsync(int id, AnulacionDto dto, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var motivo = Motivo(dto.Motivo);

        var orden = await Db.OrdenesPago
            .Include(o => o.Imputaciones).ThenInclude(i => i.ComprobanteDebito)
            .Include(o => o.Retenciones).ThenInclude(r => r.Concepto)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new NoEncontradoException($"Orden de pago {id} no encontrada.");
        ControlarVersion(orden, dto.RowVersion);
        if (orden.Anulada) throw new NegocioException($"La orden de pago {orden.Numero} ya está anulada.");

        Db.ImputacionesProveedor.RemoveRange(orden.Anular(DateTime.UtcNow, motivo));

        var periodo = AcumuladoRetencionMensual.PeriodoDe(orden.Fecha);
        var acumulados = await Db.AcumuladosRetencion
            .Where(a => a.ProveedorId == orden.ProveedorId && a.Periodo == periodo)
            .ToDictionaryAsync(a => a.ConceptoRetencionId, ct);
        foreach (var r in orden.Retenciones.Where(r => r.Concepto.Impuesto == ImpuestoRetencion.Ganancias))
        {
            if (!acumulados.TryGetValue(r.ConceptoRetencionId, out var acumulado)) continue;
            acumulado.BaseAcumulada = Math.Max(0, acumulado.BaseAcumulada - r.BasePago);
            acumulado.RetenidoAcumulado = Math.Max(0, acumulado.RetenidoAcumulado - r.Importe);
        }

        await GuardarAsync(ct);
        return await ObtenerAsync(id, ct);
    }

    public async Task<OrdenPagoDto> ObtenerAsync(int id, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var orden = await Db.OrdenesPago.AsNoTrackingWithIdentityResolution()
            .Include(o => o.Proveedor)
            .Include(o => o.Medios)
            .Include(o => o.Retenciones).ThenInclude(r => r.Concepto)
            .Include(o => o.Imputaciones).ThenInclude(i => i.ComprobanteDebito)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new NoEncontradoException($"Orden de pago {id} no encontrada.");
        return orden.ADto();
    }

    public async Task<List<OrdenPagoDto>> ListarAsync(int? proveedorId, DateTime? desde, DateTime? hasta, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var query = Db.OrdenesPago.AsNoTracking()
            .Include(o => o.Proveedor).Include(o => o.Medios).Include(o => o.Retenciones).ThenInclude(r => r.Concepto)
            .AsSplitQuery();
        if (proveedorId.HasValue) query = query.Where(o => o.ProveedorId == proveedorId.Value);
        if (desde.HasValue) query = query.Where(o => o.Fecha >= desde.Value);
        if (hasta.HasValue) query = query.Where(o => o.Fecha < hasta.Value.Date.AddDays(1));

        var ordenes = await query.OrderByDescending(o => o.Numero).Take(500).ToListAsync(ct);
        return ordenes.Select(o => o.ADto()).ToList();
    }

    /// <summary>Datos del certificado de una retención practicada (la "foto" del cálculo).</summary>
    public async Task<CertificadoRetencionDto> CertificadoAsync(int retencionId, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var r = await Db.OrdenesPagoRetenciones.AsNoTracking()
            .Include(x => x.Concepto).Include(x => x.OrdenPago).ThenInclude(o => o.Proveedor)
            .FirstOrDefaultAsync(x => x.Id == retencionId, ct)
            ?? throw new NoEncontradoException($"Retención {retencionId} no encontrada.");
        if (r.NumeroCertificado is not int numero)
            throw new NoEncontradoException("No corresponde certificado: no se practicó retención.");

        var agente = await Db.Clientes.AsNoTracking().FirstAsync(c => c.Id == ClienteId, ct);
        var sujeto = r.OrdenPago.Proveedor;
        return new CertificadoRetencionDto(
            numero, r.OrdenPago.Anulada, r.OrdenPago.Fecha, r.OrdenPago.Numero,
            agente.RazonSocial ?? agente.NombreComercio, agente.Cuit,
            sujeto.RazonSocial ?? sujeto.Nombre, sujeto.Cuit, sujeto.Domicilio,
            r.Concepto.Impuesto, r.Concepto.Codigo, r.Concepto.Descripcion,
            r.BasePago, r.BaseAcumuladaAnterior, r.RetenidoAnterior, r.MinimoNoSujeto, r.Alicuota, r.PorcentajeExclusion, r.Importe);
    }

    // ---------- armado ----------

    private sealed record Armado(OrdenPago Orden, PrevisualizacionOrdenPagoDto Previsualizacion);

    /// <summary>
    /// Arma la orden en el contexto (sin guardar): créditos aplicados, retenciones, medios e imputaciones.
    /// Con emitir = false no exige medios ni imputa la orden (previsualización).
    /// </summary>
    private async Task<Armado> ArmarAsync(OrdenPagoCrearDto dto, bool emitir, CancellationToken ct)
    {
        var fecha = dto.Fecha ?? DateTime.UtcNow;
        if (fecha > DateTime.UtcNow.AddDays(1)) throw new NegocioException("La fecha de la orden no puede ser futura.");

        var proveedor = await ProveedorAsync(dto.ProveedorId, ct);
        var debitos = await DebitosAsync(proveedor, dto.Comprobantes ?? [], ct);
        var creditos = await CreditosAsync(proveedor, dto.Creditos ?? [], ct);
        var anticipo = dto.Anticipo == 0 ? 0 : ImportePositivo(dto.Anticipo, "Anticipo");
        if (debitos.Count == 0 && anticipo == 0)
            throw new NegocioException("Indique los comprobantes a pagar o un importe de anticipo.");

        // 1) NC y anticipos anteriores cancelan primero; la orden paga el resto de cada comprobante
        var restantes = AplicarCreditos(debitos, creditos, fecha);
        var aCancelar = restantes.Sum() + anticipo;
        if (aCancelar <= 0)
            throw new NegocioException("Los créditos cubren todo lo seleccionado: use \"Aplicar créditos\" en lugar de una orden de pago.");

        var orden = new OrdenPago
        {
            ClienteId = ClienteId,
            Proveedor = proveedor,
            ProveedorId = proveedor.Id,
            Fecha = fecha,
            Observaciones = Limpiar(dto.Observaciones, 500, "Las observaciones")
        };

        // 2) Ganancias automática sobre lo que paga esta orden (no sobre lo cancelado con créditos)
        var periodo = AcumuladoRetencionMensual.PeriodoDe(fecha);
        var acumulados = await Db.AcumuladosRetencion
            .Where(a => a.ProveedorId == proveedor.Id && a.Periodo == periodo)
            .ToListAsync(ct);
        var pagos = debitos.Select((d, i) => ((ComprobanteProveedor?)d.Comprobante, restantes[i]))
            .Where(p => p.Item2 > 0).ToList();
        if (anticipo > 0) pagos.Add((null, anticipo));

        orden.AplicarRetencionesGanancias(pagos, (concepto, per) =>
        {
            var acumulado = acumulados.FirstOrDefault(a => a.ConceptoRetencionId == concepto.Id);
            if (acumulado is null)
            {
                acumulado = new AcumuladoRetencionMensual
                {
                    ClienteId = ClienteId, ProveedorId = proveedor.Id, Proveedor = proveedor,
                    ConceptoRetencionId = concepto.Id, Concepto = concepto, Periodo = per
                };
                acumulados.Add(acumulado);
                Db.AcumuladosRetencion.Add(acumulado);
            }
            return acumulado;
        });

        // 3) Retenciones manuales (IVA, IIBB, SUSS)
        await CargarRetencionesManualesAsync(orden, dto.RetencionesManuales ?? [], ct);

        var totalRetenciones = orden.Retenciones.Sum(r => r.Importe);
        var neto = aCancelar - totalRetenciones;
        if (neto < 0) throw new NegocioException("Las retenciones superan el importe a pagar.");

        var previsualizacion = new PrevisualizacionOrdenPagoDto(
            debitos.Sum(d => d.Importe), creditos.Sum(c => c.Importe), anticipo, aCancelar,
            orden.Retenciones.Select(r => r.ADto()).ToList(), totalRetenciones, neto);

        if (emitir)
        {
            // 4) Medios: deben sumar exactamente el neto a pagar
            CargarMedios(orden, dto.Medios ?? [], fecha);
            var totalMedios = orden.Medios.Sum(m => m.Importe);
            if (Math.Abs(totalMedios - neto) > Tolerancia)
                throw new NegocioException($"Los medios de pago suman {totalMedios:N2} y el neto a pagar es {neto:N2}.");

            // 5) Totales e imputaciones de la orden (lo que sobra queda como anticipo en orden.Saldo)
            orden.CalcularTotales();
            for (var i = 0; i < debitos.Count; i++)
                if (restantes[i] > 0)
                    ImputacionProveedor.ConOrdenPago(orden, debitos[i].Comprobante, restantes[i], fecha);

            Db.OrdenesPago.Add(orden);
        }

        return new Armado(orden, previsualizacion);
    }

    private async Task CargarRetencionesManualesAsync(OrdenPago orden, List<RetencionManualDto> manuales, CancellationToken ct)
    {
        if (manuales.Count == 0) return;
        if (manuales.GroupBy(m => m.ConceptoRetencionId).Any(g => g.Count() > 1))
            throw new NegocioException("Hay retenciones manuales repetidas.");

        var ids = manuales.Select(m => m.ConceptoRetencionId).ToList();
        var conceptos = await Db.ConceptosRetencion.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);

        foreach (var m in manuales)
        {
            var concepto = conceptos.GetValueOrDefault(m.ConceptoRetencionId)
                ?? throw new NegocioException("Concepto de retención inexistente.");
            if (!concepto.Activo) throw new NegocioException($"El concepto {concepto.Descripcion} está inactivo.");
            if (concepto.CalculoAutomatico)
                throw new NegocioException("La retención de Ganancias se calcula automáticamente.");
            if (m.BaseImponible < 0 || m.Alicuota is < 0 or > 100)
                throw new NegocioException($"{concepto.Descripcion}: base o alícuota inválida.");

            orden.Retenciones.Add(new OrdenPagoRetencion
            {
                ClienteId = ClienteId,
                Concepto = concepto,
                BasePago = DosDecimales(m.BaseImponible, concepto.Descripcion),
                Alicuota = m.Alicuota,
                Importe = ImportePositivo(m.Importe, concepto.Descripcion)
            });
        }
    }

    private static void CargarMedios(OrdenPago orden, List<MedioPagoCrearDto> medios, DateTime fecha)
    {
        foreach (var m in medios)
        {
            if (!Enum.IsDefined(m.Medio)) throw new NegocioException("Medio de pago inválido.");
            var medio = new OrdenPagoMedio
            {
                Medio = m.Medio,
                Importe = ImportePositivo(m.Importe, m.Medio.ToString()),
                Referencia = Limpiar(m.Referencia, 100, "La referencia")
            };

            if (m.Medio is MedioPagoProveedor.Cheque or MedioPagoProveedor.ECheq)
            {
                medio.Banco = Limpiar(m.Banco, 100, "El banco") ?? throw new NegocioException("Indique el banco del cheque.");
                medio.NumeroCheque = Limpiar(m.NumeroCheque, 30, "El número de cheque") ?? throw new NegocioException("Indique el número del cheque.");
                medio.FechaEmisionCheque = m.FechaEmisionCheque ?? fecha;
                medio.FechaPagoCheque = m.FechaPagoCheque ?? medio.FechaEmisionCheque;
                if (medio.FechaPagoCheque < medio.FechaEmisionCheque)
                    throw new NegocioException("La fecha de pago del cheque no puede ser anterior a su emisión.");
            }
            else if (m.Banco is not null || m.NumeroCheque is not null || m.FechaPagoCheque is not null)
                throw new NegocioException("Los datos de cheque solo corresponden a cheques y eCheq.");

            orden.Medios.Add(medio);
        }
    }
}
