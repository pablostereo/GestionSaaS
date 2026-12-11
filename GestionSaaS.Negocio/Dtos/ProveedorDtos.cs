using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Negocio.Dtos;

/// <remarks>
/// Datos fiscales opcionales: null = sin cambios (al crear, los valores por defecto).
/// ConceptoGananciasId = 0 quita el concepto (no se le retiene Ganancias).
/// </remarks>
public record ProveedorGuardarDto(
    string Nombre, string? Cuit, string? Telefono, string? Email,
    string? RazonSocial = null, string? Domicilio = null, CondicionIva? CondicionIva = null,
    bool? InscriptoGanancias = null, int? ConceptoGananciasId = null);

public record ProveedorDto(
    int Id,
    string Nombre,
    string? Cuit,
    string? Telefono,
    string? Email,
    bool Activo,
    int CantidadCompras,
    decimal TotalComprado,
    DateTime? UltimaCompra,
    string? RazonSocial,
    string? Domicilio,
    CondicionIva CondicionIva,
    bool InscriptoGanancias,
    int? ConceptoGananciasId);
