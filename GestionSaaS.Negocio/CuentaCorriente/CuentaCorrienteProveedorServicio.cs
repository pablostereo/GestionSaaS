using GestionSaaS.Entidades;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Datos;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Excepciones;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Negocio.CuentaCorriente;

/// <summary>
/// Consultas de cuenta corriente. Saldo = Σ débitos − Σ créditos − Σ órdenes de pago (sin anulados),
/// que es lo mismo que Σ saldo de débitos − Σ saldo de créditos − Σ anticipos.
/// Las sumas se hacen en memoria (SQLite no suma decimales en la base).
/// </summary>
public class CuentaCorrienteProveedorServicio(AppDbContext db, IClienteActual clienteActual)
    : CuentaCorrienteServicioBase(db, clienteActual)
{
    /// <summary>Saldo de cada proveedor. Por defecto solo los que tienen movimientos.</summary>
    public async Task<List<SaldoProveedorDto>> SaldosAsync(bool incluirSinMovimientos = false, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var ahora = DateTime.UtcNow;

        var proveedores = await Db.Proveedores.AsNoTracking().OrderBy(p => p.Nombre).ToListAsync(ct);
        var comprobantes = (await Db.ComprobantesProveedor.AsNoTracking()
                .Where(c => c.FechaAnulacion == null)
                .Select(c => new { c.ProveedorId, c.Tipo, c.Saldo, c.FechaVencimiento })
                .ToListAsync(ct))
            .ToLookup(c => c.ProveedorId);
        var anticipos = (await Db.OrdenesPago.AsNoTracking()
                .Where(o => o.FechaAnulacion == null)
                .Select(o => new { o.ProveedorId, o.Saldo })
                .ToListAsync(ct))
            .ToLookup(o => o.ProveedorId);

        return proveedores
            .Where(p => incluirSinMovimientos || comprobantes[p.Id].Any() || anticipos[p.Id].Any())
            .Select(p =>
            {
                var pendientes = comprobantes[p.Id].Where(c => c.Tipo.EsDebito() && c.Saldo != 0).ToList();
                var deuda = pendientes.Sum(c => c.Saldo);
                var aFavor = comprobantes[p.Id].Where(c => !c.Tipo.EsDebito()).Sum(c => c.Saldo) + anticipos[p.Id].Sum(o => o.Saldo);
                return new SaldoProveedorDto(
                    p.Id, p.Nombre, p.Cuit, p.Activo, deuda, aFavor, deuda - aFavor,
                    pendientes.Where(c => c.FechaVencimiento < ahora).Sum(c => c.Saldo),
                    pendientes.Count,
                    pendientes.Where(c => c.FechaVencimiento >= ahora).Min(c => c.FechaVencimiento));
            })
            .OrderByDescending(s => s.Saldo)
            .ToList();
    }

    /// <summary>Movimientos con saldo acumulado, comprobantes pendientes y anticipos de un proveedor.</summary>
    public async Task<CuentaCorrienteDto> ObtenerAsync(int proveedorId, DateTime? desde, DateTime? hasta, CancellationToken ct = default)
    {
        await ValidarClienteAsync(ct);
        var proveedor = await Db.Proveedores.AsNoTracking().FirstOrDefaultAsync(p => p.Id == proveedorId, ct)
            ?? throw new NoEncontradoException($"Proveedor {proveedorId} no encontrado.");

        var comprobantes = await Db.ComprobantesProveedor.AsNoTracking()
            .Include(c => c.Alicuotas).Include(c => c.Tributos).AsSplitQuery()
            .Where(c => c.ProveedorId == proveedorId && c.FechaAnulacion == null)
            .ToListAsync(ct);
        var ordenes = await Db.OrdenesPago.AsNoTracking()
            .Where(o => o.ProveedorId == proveedorId && o.FechaAnulacion == null)
            .ToListAsync(ct);

        var movimientos = comprobantes
            .Select(c => (Fecha: c.FechaEmision, Orden: 0, c.Id, Tipo: Descripcion(c.Tipo), Numero: c.NumeroCompleto,
                          ComprobanteId: (int?)c.Id, OrdenPagoId: (int?)null,
                          Debito: c.Tipo.EsDebito() ? c.Total : 0m, Credito: c.Tipo.EsDebito() ? 0m : c.Total))
            .Concat(ordenes.Select(o => (o.Fecha, Orden: 1, o.Id, Tipo: "Orden de pago", Numero: o.Numero.ToString("D8"),
                                         ComprobanteId: (int?)null, OrdenPagoId: (int?)o.Id, Debito: 0m, Credito: o.Total)))
            .OrderBy(m => m.Fecha).ThenBy(m => m.Orden).ThenBy(m => m.Id)
            .ToList();

        var hastaExclusivo = hasta?.Date.AddDays(1);
        var saldoAnterior = movimientos.Where(m => m.Fecha < desde).Sum(m => m.Debito - m.Credito);
        var saldo = saldoAnterior;
        var lista = new List<MovimientoCuentaCorrienteDto>();
        foreach (var m in movimientos.Where(m => (desde is null || m.Fecha >= desde) && (hastaExclusivo is null || m.Fecha < hastaExclusivo)))
        {
            saldo += m.Debito - m.Credito;
            lista.Add(new(m.Fecha, m.Tipo, m.Numero, m.ComprobanteId, m.OrdenPagoId, m.Debito, m.Credito, saldo));
        }

        foreach (var c in comprobantes) c.Proveedor = proveedor;
        return new CuentaCorrienteDto(
            proveedor.Id, proveedor.Nombre, desde, hasta, saldoAnterior, lista, saldo,
            comprobantes.Where(c => c.Saldo != 0).OrderBy(c => c.FechaVencimiento ?? c.FechaEmision).Select(c => c.ADto()).ToList(),
            ordenes.Where(o => o.Saldo != 0).OrderBy(o => o.Fecha).Select(o => new AnticipoDto(o.Id, o.Numero, o.Fecha, o.Total, o.Saldo)).ToList());
    }

    private static string Descripcion(TipoComprobanteProveedor tipo) => tipo switch
    {
        TipoComprobanteProveedor.Factura => "Factura",
        TipoComprobanteProveedor.NotaDebito => "Nota de débito",
        TipoComprobanteProveedor.NotaCredito => "Nota de crédito",
        TipoComprobanteProveedor.DebitoInterno => "Débito interno",
        TipoComprobanteProveedor.CreditoInterno => "Crédito interno",
        _ => tipo.ToString()
    };
}
