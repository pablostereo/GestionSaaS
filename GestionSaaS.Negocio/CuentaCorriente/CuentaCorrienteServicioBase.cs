using GestionSaaS.Entidades;
using GestionSaaS.Entidades.Comun;
using GestionSaaS.Entidades.Datos;
using GestionSaaS.Entidades.Enums;
using GestionSaaS.Negocio.Dtos;
using GestionSaaS.Negocio.Excepciones;
using GestionSaaS.Negocio.Servicios;
using Microsoft.EntityFrameworkCore;

namespace GestionSaaS.Negocio.CuentaCorriente;

/// <summary>
/// Validaciones y operaciones compartidas por comprobantes y órdenes de pago:
/// carga de débitos y créditos a imputar, reparto de créditos, control de versión y guardado.
/// </summary>
public abstract class CuentaCorrienteServicioBase(AppDbContext db, IClienteActual clienteActual)
    : ServicioBase(db, clienteActual)
{
    /// <summary>Diferencia máxima aceptada al comparar importes (redondeos).</summary>
    protected const decimal Tolerancia = 0.005m;

    /// <summary>Proveedor con lo necesario para calcular retenciones (concepto, escala y exclusiones).</summary>
    protected async Task<Proveedor> ProveedorAsync(int id, CancellationToken ct) =>
        await Db.Proveedores
            .Include(p => p.ConceptoGanancias).ThenInclude(c => c!.Escala)
            .Include(p => p.Exclusiones)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
        ?? throw new NoEncontradoException($"Proveedor {id} no encontrado.");

    /// <summary>Importe positivo con hasta 2 decimales.</summary>
    protected static decimal ImportePositivo(decimal valor, string que)
    {
        if (valor <= 0) throw new NegocioException($"{que}: el importe debe ser mayor a cero.");
        return DosDecimales(valor, que);
    }

    protected static decimal DosDecimales(decimal valor, string que)
    {
        if (decimal.Round(valor, 2) != valor) throw new NegocioException($"{que}: el importe admite hasta 2 decimales.");
        return valor;
    }

    protected static string Motivo(string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo)) throw new NegocioException("Indique el motivo de la anulación.");
        if (motivo.Trim().Length > 300) throw new NegocioException("El motivo no puede superar 300 caracteres.");
        return motivo.Trim();
    }

    protected static string? Limpiar(string? texto, int largo, string que)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        if (texto.Trim().Length > largo) throw new NegocioException($"{que} no puede superar {largo} caracteres.");
        return texto.Trim();
    }

    /// <summary>Comprobantes de débito a cancelar, validados contra su saldo.</summary>
    protected async Task<List<(ComprobanteProveedor Comprobante, decimal Importe)>> DebitosAsync(
        Proveedor proveedor, List<ImputacionCrearDto> items, CancellationToken ct)
    {
        if (items.GroupBy(i => i.ComprobanteId).Any(g => g.Count() > 1))
            throw new NegocioException("Hay comprobantes repetidos.");

        var ids = items.Select(i => i.ComprobanteId).ToList();
        var comprobantes = await Db.ComprobantesProveedor
            .Include(c => c.ConceptoGanancias).ThenInclude(k => k!.Escala)
            .Where(c => ids.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, ct);

        return items.Select(i =>
        {
            var c = comprobantes.GetValueOrDefault(i.ComprobanteId)
                ?? throw new NoEncontradoException($"Comprobante {i.ComprobanteId} no encontrado.");
            if (c.ProveedorId != proveedor.Id) throw new NegocioException($"El comprobante {c.NumeroCompleto} es de otro proveedor.");
            if (!c.Tipo.EsDebito()) throw new NegocioException($"{c.NumeroCompleto} no es un comprobante a pagar (factura, ND o débito interno).");
            if (c.FechaAnulacion is not null) throw new NegocioException($"El comprobante {c.NumeroCompleto} está anulado.");
            var importe = ImportePositivo(i.Importe, c.NumeroCompleto);
            if (importe > c.Saldo) throw new NegocioException($"{c.NumeroCompleto}: el importe supera el saldo pendiente ({c.Saldo:N2}).");
            return (c, importe);
        }).ToList();
    }

    /// <summary>Créditos a aplicar (NC / crédito interno o anticipo de una orden anterior), validados contra su saldo.</summary>
    protected async Task<List<(ComprobanteProveedor? Comprobante, OrdenPago? Orden, decimal Importe)>> CreditosAsync(
        Proveedor proveedor, List<CreditoAplicadoDto> items, CancellationToken ct)
    {
        if (items.Any(i => (i.ComprobanteId is null) == (i.OrdenPagoId is null)))
            throw new NegocioException("Cada crédito debe ser una nota de crédito o un anticipo, no ambos.");
        if (items.Where(i => i.ComprobanteId is not null).GroupBy(i => i.ComprobanteId).Any(g => g.Count() > 1)
            || items.Where(i => i.OrdenPagoId is not null).GroupBy(i => i.OrdenPagoId).Any(g => g.Count() > 1))
            throw new NegocioException("Hay créditos repetidos.");

        var idsComprobantes = items.Where(i => i.ComprobanteId is not null).Select(i => i.ComprobanteId!.Value).ToList();
        var idsOrdenes = items.Where(i => i.OrdenPagoId is not null).Select(i => i.OrdenPagoId!.Value).ToList();
        var comprobantes = await Db.ComprobantesProveedor.Where(c => idsComprobantes.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        var ordenes = await Db.OrdenesPago.Where(o => idsOrdenes.Contains(o.Id)).ToDictionaryAsync(o => o.Id, ct);

        return items.Select(i =>
        {
            if (i.ComprobanteId is int idC)
            {
                var c = comprobantes.GetValueOrDefault(idC) ?? throw new NoEncontradoException($"Comprobante {idC} no encontrado.");
                if (c.ProveedorId != proveedor.Id) throw new NegocioException($"El comprobante {c.NumeroCompleto} es de otro proveedor.");
                if (c.Tipo.EsDebito()) throw new NegocioException($"{c.NumeroCompleto} no es un crédito (nota de crédito o crédito interno).");
                if (c.FechaAnulacion is not null) throw new NegocioException($"El comprobante {c.NumeroCompleto} está anulado.");
                var importe = ImportePositivo(i.Importe, c.NumeroCompleto);
                if (importe > c.Saldo) throw new NegocioException($"{c.NumeroCompleto}: el importe supera el crédito disponible ({c.Saldo:N2}).");
                return ((ComprobanteProveedor?)c, (OrdenPago?)null, importe);
            }

            var idO = i.OrdenPagoId!.Value;
            var o = ordenes.GetValueOrDefault(idO) ?? throw new NoEncontradoException($"Orden de pago {idO} no encontrada.");
            if (o.ProveedorId != proveedor.Id) throw new NegocioException($"La orden de pago {o.Numero} es de otro proveedor.");
            if (o.Anulada) throw new NegocioException($"La orden de pago {o.Numero} está anulada.");
            var anticipo = ImportePositivo(i.Importe, $"Anticipo OP {o.Numero}");
            if (anticipo > o.Saldo) throw new NegocioException($"OP {o.Numero}: el importe supera el anticipo disponible ({o.Saldo:N2}).");
            return (null, o, anticipo);
        }).ToList();
    }

    /// <summary>
    /// Aplica los créditos a los débitos en el orden recibido (cada crédito cubre el primer débito con resto).
    /// Crea las imputaciones y devuelve, para cada débito, lo que queda por cancelar.
    /// </summary>
    protected List<decimal> AplicarCreditos(
        List<(ComprobanteProveedor Comprobante, decimal Importe)> debitos,
        List<(ComprobanteProveedor? Comprobante, OrdenPago? Orden, decimal Importe)> creditos,
        DateTime fecha)
    {
        var restantes = debitos.Select(d => d.Importe).ToList();
        var i = 0;

        foreach (var credito in creditos)
        {
            var queda = credito.Importe;
            while (queda > 0)
            {
                while (i < restantes.Count && restantes[i] == 0) i++;
                if (i == restantes.Count)
                    throw new NegocioException("Los créditos aplicados superan el importe de los comprobantes a cancelar.");

                var importe = Math.Min(queda, restantes[i]);
                var debito = debitos[i].Comprobante;
                Db.ImputacionesProveedor.Add(credito.Orden is not null
                    ? ImputacionProveedor.ConOrdenPago(credito.Orden, debito, importe, fecha)
                    : ImputacionProveedor.ConComprobanteCredito(credito.Comprobante!, debito, importe, fecha));
                restantes[i] -= importe;
                queda -= importe;
            }
        }

        return restantes;
    }

    /// <summary>Usa el RowVersion que tenía el cliente: si otro lo modificó después, el guardado falla.</summary>
    protected void ControlarVersion<T>(T entidad, string? rowVersion) where T : class, IVersionado
    {
        if (string.IsNullOrWhiteSpace(rowVersion)) return;
        byte[] original;
        try { original = Convert.FromBase64String(rowVersion); }
        catch (FormatException) { throw new NegocioException("Versión del registro inválida."); }
        Db.Entry(entidad).Property(e => e.RowVersion).OriginalValue = original;
    }

    /// <summary>Guarda en una transacción y traduce los conflictos a mensajes de negocio.</summary>
    protected async Task GuardarAsync(CancellationToken ct)
    {
        await using var tx = await Db.Database.BeginTransactionAsync(ct);
        try
        {
            await Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictoException("Otra operación modificó estos saldos al mismo tiempo. Actualice los datos y vuelva a intentar.");
        }
        catch (DbUpdateException ex) when (ErroresBaseDatos.EsDuplicado(ex))
        {
            throw new ConflictoException("Otro registro con el mismo número se grabó al mismo tiempo. Vuelva a intentar.");
        }
    }
}
