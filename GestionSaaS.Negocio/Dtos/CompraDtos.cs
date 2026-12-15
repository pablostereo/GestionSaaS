namespace GestionSaaS.Negocio.Dtos;

public record CompraItemCrearDto(int ProductoId, decimal Cantidad, decimal CostoUnitario);

/// <summary>Reposición de mercadería: proveedor + productos. El total se calcula solo.</summary>
/// <remarks>
/// CostoUnitario: sin IVA si el comercio es Responsable Inscripto, con IVA en otro caso (ver ReglaIvaCompra).
/// Factura (opcional): se registra la factura del proveedor en la misma transacción.
/// NumeroComprobante: nº de remito u otra referencia.
/// </remarks>
public record CompraCrearDto(
    int ProveedorId,
    List<CompraItemCrearDto> Items,
    string? NumeroComprobante,
    string? Observaciones,
    DateTime? Fecha,
    FacturaDeCompraDto? Factura = null);

public record CompraItemDto(int ProductoId, string Producto, decimal Cantidad, decimal CostoUnitario, decimal Subtotal);

public record CompraDto(
    int Id,
    DateTime Fecha,
    int ProveedorId,
    string Proveedor,
    string? NumeroComprobante,
    string? Observaciones,
    decimal MontoTotal,
    List<CompraItemDto> Items,
    int? FacturaId,
    string? Factura);   // "A-0003-00012841"; null = compra sin facturar
public record CostoIncluyeIvaDto(bool CostoIncluyeIva);
