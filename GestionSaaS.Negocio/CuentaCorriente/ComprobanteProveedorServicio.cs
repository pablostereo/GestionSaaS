using GestionSaaS.Entidades;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Datos;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Excepciones;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Negocio.CuentaCorriente;

/// <summary>
/// Comprobantes de proveedor (Factura, ND, NC, débito/crédito interno). Mueven la cuenta corriente,
/// nunca el stock: la mercadería la mueve Compra, y su factura se arma desde la compra.
/// </summary>
public class ComprobanteProveedorServicio(AppDbContext db, IClienteActual clienteActual)
    : CuentaCorrienteServicioBase(db, clienteActual)
{
    /// <summary>Comprobante sin compra: servicios, ND, NC, ajustes internos.</summary>
    public async Task<ComprobanteDto> CrearAsync(ComprobanteCrearDto dto, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        if (!Enum.IsDefined(dto.Tipo)) throw new NegocioException("Tipo de comprobante inválido.");

        var proveedor = await ProveedorActivoAsync(dto.ProveedorId, ct);
        var comprobante = new ComprobanteProveedor
        {
            ClienteId = ClienteId,
            Proveedor = proveedor,
            Tipo = dto.Tipo,
            NoGravado = Math.Max(0, DosDecimales(dto.NoGravado, "No gravado")),
            Exento = Math.Max(0, DosDecimales(dto.Exento, "Exento")),
            Observaciones = Limpiar(dto.Observaciones, 500, "Las observaciones")
        };
        if (dto.NoGravado < 0 || dto.Exento < 0) throw new NegocioException("Los importes no pueden ser negativos.");

        if (dto.Tipo.EsInterno())
        {
            // No fiscales: X-0000-correlativo por tipo
            if (dto.Alicuotas?.Count > 0 || dto.Tributos?.Count > 0)
                throw new NegocioException("Los ajustes internos no llevan IVA ni percepciones.");
            comprobante.Letra = LetraComprobante.X;
            comprobante.PuntoVenta = 0;
            comprobante.Numero = (await Db.ComprobantesProveedor
                .Where(c => c.Tipo == dto.Tipo && c.PuntoVenta == 0)
                .MaxAsync(c => (long?)c.Numero, ct) ?? 0) + 1;
        }
        else
        {
            ValidarNumeracion(dto.Letra, dto.PuntoVenta, dto.Numero);
            (comprobante.Letra, comprobante.PuntoVenta, comprobante.Numero) = (dto.Letra, dto.PuntoVenta, dto.Numero);
            CargarIva(comprobante, dto.Alicuotas ?? []);
            CargarTributos(comprobante, dto.Tributos ?? []);
        }

        CargarFechas(comprobante, dto.FechaEmision, dto.FechaContable, dto.FechaVencimiento);
        if (dto.ConceptoGananciasId is int idConcepto)
            comprobante.ConceptoGanancias = await ConceptoGananciasAsync(idConcepto, ct);

        comprobante.CalcularTotales();
        if (comprobante.Total <= 0) throw new NegocioException("El comprobante no tiene importe.");

        await ValidarDuplicadoAsync(comprobante, ct);
        Db.ComprobantesProveedor.Add(comprobante);
        await GuardarAsync(ct);
        return await ObtenerAsync(comprobante.Id, ct);
    }

    /// <summary>Factura una compra ya registrada que todavía no tiene factura.</summary>
    public async Task<ComprobanteDto> FacturarCompraAsync(int compraId, FacturaDeCompraDto dto, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);

        var compra = await Db.Compras.Include(c => c.Factura).FirstOrDefaultAsync(c => c.Id == compraId, ct)
            ?? throw new NoEncontradoException($"Compra {compraId} no encontrada.");
        if (compra.Factura is not null)
            throw new NegocioException($"La compra ya está facturada ({compra.Factura.NumeroCompleto}).");

        var proveedor = await ProveedorActivoAsync(compra.ProveedorId, ct);
        var factura = await ArmarFacturaDeCompraAsync(compra, proveedor, dto, ct);

        await GuardarAsync(ct);
        return await ObtenerAsync(factura.Id, ct);
    }

    /// <summary>
    /// Arma (sin guardar) la factura de una compra. Lo usa también CompraServicio para registrar
    /// compra + factura en la misma transacción. Los importes salen de <see cref="ReglaIvaCompra"/>.
    /// </summary>
    public async Task<ComprobanteProveedor> ArmarFacturaDeCompraAsync(Compra compra, Proveedor proveedor, FacturaDeCompraDto dto, CancellationToken ct)
    {
        if (compra.MontoTotal <= 0) throw new NegocioException("La compra no tiene importe para facturar.");
        if (dto.Alicuota is AlicuotaIva a && !Enum.IsDefined(a)) throw new NegocioException("Alícuota de IVA inválida.");
        ValidarNumeracion(dto.Letra, dto.PuntoVenta, dto.Numero);

        var condicion = await Db.Clientes.Where(c => c.Id == ClienteId).Select(c => c.CondicionIva).FirstAsync(ct);
        var factura = new ComprobanteProveedor
        {
            ClienteId = ClienteId,
            Proveedor = proveedor,
            Compra = compra,
            Tipo = TipoComprobanteProveedor.Factura,
            Letra = dto.Letra,
            PuntoVenta = dto.PuntoVenta,
            Numero = dto.Numero,
            Observaciones = Limpiar(dto.Observaciones, 500, "Las observaciones")
        };
        CargarFechas(factura, dto.FechaEmision ?? compra.Fecha, null, dto.FechaVencimiento);
        CargarTributos(factura, dto.Tributos ?? []);
        ReglaIvaCompra.Desglosar(factura, compra.MontoTotal, condicion, dto.Alicuota ?? AlicuotaIva.Veintiuno);

        await ValidarDuplicadoAsync(factura, ct);
        Db.ComprobantesProveedor.Add(factura);
        return factura;
    }

    /// <summary>Anula un comprobante sin imputaciones. Si facturaba una compra, la compra queda sin facturar.</summary>
    public async Task<ComprobanteDto> AnularAsync(int id, AnulacionDto dto, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var motivo = Motivo(dto.Motivo);

        var comprobante = await Db.ComprobantesProveedor.Include(c => c.Compra).FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NoEncontradoException($"Comprobante {id} no encontrado.");
        ControlarVersion(comprobante, dto.RowVersion);

        if (comprobante.FechaAnulacion is not null)
            throw new NegocioException("El comprobante ya está anulado.");
        if (comprobante.Saldo != comprobante.Total)
            throw new NegocioException("El comprobante tiene imputaciones: primero anule las órdenes de pago o desaplique los créditos que lo afectan.");

        comprobante.Anular(DateTime.UtcNow, motivo);
        await GuardarAsync(ct);
        return await ObtenerAsync(id, ct);
    }

    /// <summary>Aplica NC, créditos internos o anticipos a comprobantes de débito, sin emitir una orden de pago.</summary>
    public async Task<List<ComprobanteDto>> AplicarCreditosAsync(AplicarCreditosDto dto, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var fecha = dto.Fecha ?? DateTime.UtcNow;
        if (fecha > DateTime.UtcNow.AddDays(1)) throw new NegocioException("La fecha no puede ser futura.");

        var proveedor = await ProveedorAsync(dto.ProveedorId, ct);
        var debitos = await DebitosAsync(proveedor, dto.Comprobantes ?? [], ct);
        var creditos = await CreditosAsync(proveedor, dto.Creditos ?? [], ct);
        if (debitos.Count == 0 || creditos.Count == 0)
            throw new NegocioException("Indique los comprobantes a cancelar y los créditos a aplicar.");
        if (Math.Abs(debitos.Sum(d => d.Importe) - creditos.Sum(c => c.Importe)) > Tolerancia)
            throw new NegocioException("Lo aplicado de créditos debe ser igual a lo cancelado de comprobantes.");

        AplicarCreditos(debitos, creditos, fecha);
        await GuardarAsync(ct);

        var resultado = new List<ComprobanteDto>();
        foreach (var (c, _) in debitos) resultado.Add(await ObtenerAsync(c.Id, ct));
        return resultado;
    }

    /// <summary>Deshace la aplicación de una NC / crédito interno. Los pagos se deshacen anulando la orden de pago.</summary>
    public async Task DesaplicarCreditoAsync(int imputacionId, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var imputacion = await Db.ImputacionesProveedor
            .Include(i => i.ComprobanteDebito).Include(i => i.ComprobanteCredito)
            .FirstOrDefaultAsync(i => i.Id == imputacionId, ct)
            ?? throw new NoEncontradoException($"Imputación {imputacionId} no encontrada.");
        if (imputacion.ComprobanteCredito is null)
            throw new NegocioException("Es un pago: para deshacerlo anule la orden de pago.");

        imputacion.Revertir();
        Db.ImputacionesProveedor.Remove(imputacion);
        await GuardarAsync(ct);
    }

    public async Task<ComprobanteDto> ObtenerAsync(int id, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var comprobante = await Db.ComprobantesProveedor.AsNoTrackingWithIdentityResolution()
            .Include(c => c.Proveedor)
            .Include(c => c.Alicuotas)
            .Include(c => c.Tributos)
            .Include(c => c.ImputacionesRecibidas).ThenInclude(i => i.OrdenPago)
            .Include(c => c.ImputacionesRecibidas).ThenInclude(i => i.ComprobanteCredito)
            .Include(c => c.ImputacionesAplicadas).ThenInclude(i => i.ComprobanteDebito)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NoEncontradoException($"Comprobante {id} no encontrado.");
        return comprobante.ADto();
    }

    /// <param name="soloPendientes">Solo los no anulados con saldo (deuda o crédito sin aplicar).</param>
    public async Task<List<ComprobanteDto>> ListarAsync(int? proveedorId, TipoComprobanteProveedor? tipo, bool soloPendientes,
                                                        DateTime? desde, DateTime? hasta, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);

        var query = Db.ComprobantesProveedor.AsNoTracking()
            .Include(c => c.Proveedor).Include(c => c.Alicuotas).Include(c => c.Tributos).AsSplitQuery();
        if (proveedorId.HasValue) query = query.Where(c => c.ProveedorId == proveedorId.Value);
        if (tipo.HasValue) query = query.Where(c => c.Tipo == tipo.Value);
        if (soloPendientes) query = query.Where(c => c.FechaAnulacion == null);
        if (desde.HasValue) query = query.Where(c => c.FechaEmision >= desde.Value);
        if (hasta.HasValue) query = query.Where(c => c.FechaEmision < hasta.Value.Date.AddDays(1));

        var lista = await query.OrderByDescending(c => c.FechaEmision).ThenByDescending(c => c.Id).Take(500).ToListAsync(ct);
        // El saldo se filtra en memoria: SQLite no compara decimales en la base
        return lista.Where(c => !soloPendientes || c.Saldo != 0).Select(c => c.ADto()).ToList();
    }

    // ---------- privados ----------

    private async Task<Proveedor> ProveedorActivoAsync(int id, CancellationToken ct)
    {
        var proveedor = await ProveedorAsync(id, ct);
        if (!proveedor.Activo) throw new NegocioException($"El proveedor {proveedor.Nombre} está inactivo.");
        return proveedor;
    }

    private async Task<ConceptoRetencion> ConceptoGananciasAsync(int id, CancellationToken ct)
    {
        var concepto = await Db.ConceptosRetencion.Include(c => c.Escala).FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NegocioException("Concepto de Ganancias inexistente.");
        if (concepto.Impuesto != ImpuestoRetencion.Ganancias || !concepto.Activo)
            throw new NegocioException("El concepto elegido no es un concepto de Ganancias activo.");
        return concepto;
    }

    private static void ValidarNumeracion(LetraComprobante letra, int puntoVenta, long numero)
    {
        if (!Enum.IsDefined(letra) || letra == LetraComprobante.X)
            throw new NegocioException("Letra inválida: la X es solo para ajustes internos.");
        if (puntoVenta is < 1 or > 99_999) throw new NegocioException("El punto de venta debe estar entre 1 y 99999.");
        if (numero is < 1 or > 99_999_999) throw new NegocioException("El número debe estar entre 1 y 99999999.");
    }

    private static void CargarFechas(ComprobanteProveedor c, DateTime emision, DateTime? contable, DateTime? vencimiento)
    {
        if (emision > DateTime.UtcNow.AddDays(1)) throw new NegocioException("La fecha de emisión no puede ser futura.");
        if (contable < emision) throw new NegocioException("La fecha contable no puede ser anterior a la emisión.");
        if (vencimiento < emision) throw new NegocioException("El vencimiento no puede ser anterior a la emisión.");
        c.FechaEmision = emision;
        c.FechaContable = contable ?? emision;
        c.FechaVencimiento = vencimiento;
    }

    /// <summary>IVA discriminado: solo en A y M. El importe se valida contra base × alícuota (±1 por redondeos).</summary>
    private static void CargarIva(ComprobanteProveedor c, List<ComprobanteIvaDto> lineas)
    {
        if (lineas.Count > 0 && c.Letra is not (LetraComprobante.A or LetraComprobante.M))
            throw new NegocioException($"Los comprobantes {c.Letra} no discriminan IVA: cargue el importe como no gravado.");
        if (lineas.GroupBy(l => l.Alicuota).Any(g => g.Count() > 1))
            throw new NegocioException("Hay alícuotas de IVA repetidas.");

        foreach (var l in lineas)
        {
            if (!Enum.IsDefined(l.Alicuota)) throw new NegocioException("Alícuota de IVA inválida.");
            var baseImponible = ImportePositivo(l.BaseImponible, $"IVA {l.Alicuota.Porcentaje()}%");
            var calculado = Math.Round(baseImponible * l.Alicuota.Porcentaje() / 100, 2);
            var importe = l.Importe is decimal informado ? DosDecimales(informado, "IVA") : calculado;
            if (Math.Abs(importe - calculado) > 1)
                throw new NegocioException($"El IVA {l.Alicuota.Porcentaje()}% informado ({importe:N2}) no coincide con la base ({calculado:N2}).");
            c.Alicuotas.Add(new ComprobanteProveedorIva { Alicuota = l.Alicuota, BaseImponible = baseImponible, Importe = importe });
        }
    }

    private static void CargarTributos(ComprobanteProveedor c, List<ComprobanteTributoDto> tributos)
    {
        foreach (var t in tributos)
        {
            if (!Enum.IsDefined(t.Tipo)) throw new NegocioException("Tipo de percepción inválido.");
            if (t.BaseImponible < 0 || t.Alicuota is < 0 or > 100) throw new NegocioException("Base o alícuota de percepción inválida.");
            c.Tributos.Add(new ComprobanteProveedorTributo
            {
                Tipo = t.Tipo,
                Jurisdiccion = Limpiar(t.Jurisdiccion, 50, "La jurisdicción"),
                BaseImponible = DosDecimales(t.BaseImponible, "Percepción"),
                Alicuota = t.Alicuota,
                Importe = ImportePositivo(t.Importe, "Percepción")
            });
        }
    }

    /// <summary>Mismo proveedor, tipo, letra, punto de venta y número (incluye anulados: el índice único también).</summary>
    private async Task ValidarDuplicadoAsync(ComprobanteProveedor c, CancellationToken ct)
    {
        var existente = await Db.ComprobantesProveedor.AsNoTracking()
            .Where(x => x.ProveedorId == c.Proveedor.Id && x.Tipo == c.Tipo && x.Letra == c.Letra
                     && x.PuntoVenta == c.PuntoVenta && x.Numero == c.Numero)
            .Select(x => new { x.FechaAnulacion })
            .FirstOrDefaultAsync(ct);
        if (existente is not null)
            throw new ConflictoException($"Ya está cargado el comprobante {c.NumeroCompleto} de {c.Proveedor.Nombre}"
                                       + (existente.FechaAnulacion is null ? "." : " (anulado)."));
    }
}
