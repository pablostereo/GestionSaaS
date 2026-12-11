using GestionSaaS.Entidades.Enums;

namespace GestionSaaS.Negocio.Dtos;

/// <summary>Alta de cliente: crea el comercio y su usuario de acceso (mismo email).</summary>
public record ClienteCrearDto(string NombreComercio, string Email, string Contrasena);

/// <remarks>Datos fiscales opcionales: null = sin cambios. La condición de IVA define si los costos de compra son netos o con IVA.</remarks>
public record ClienteActualizarDto(string NombreComercio, string Email,
                                   CondicionIva? CondicionIva = null, string? Cuit = null, string? RazonSocial = null);

public record RestablecerContrasenaDto(string Contrasena);

public record ClienteDto(
    Guid Id,
    string NombreComercio,
    string Email,
    DateTime FechaAlta,
    bool Activo,
    DateTime? UltimoIngreso,
    int CantidadProductos,
    int CantidadVentas,
    decimal TotalVendido,
    CondicionIva CondicionIva,
    string? Cuit,
    string? RazonSocial);
