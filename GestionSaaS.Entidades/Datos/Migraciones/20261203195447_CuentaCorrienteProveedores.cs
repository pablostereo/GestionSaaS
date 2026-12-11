using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionSaaS.Entidades.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class CuentaCorrienteProveedores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ConceptoGananciasId",
                table: "Proveedores",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CondicionIva",
                table: "Proveedores",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "ResponsableInscripto");   // proveedores existentes: igual que el default de la entidad

            migrationBuilder.AddColumn<string>(
                name: "Domicilio",
                table: "Proveedores",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "InscriptoGanancias",
                table: "Proveedores",
                type: "bit",
                nullable: false,
                defaultValue: true);   // proveedores existentes: igual que el default de la entidad

            migrationBuilder.AddColumn<string>(
                name: "RazonSocial",
                table: "Proveedores",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CondicionIva",
                table: "Clientes",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Monotributo");   // comercios existentes: igual que el default de la entidad

            migrationBuilder.AddColumn<string>(
                name: "Cuit",
                table: "Clientes",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RazonSocial",
                table: "Clientes",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ConceptosRetencion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Impuesto = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Codigo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Descripcion = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Jurisdiccion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AlicuotaInscripto = table.Column<decimal>(type: "decimal(9,4)", nullable: false),
                    AlicuotaNoInscripto = table.Column<decimal>(type: "decimal(9,4)", nullable: false),
                    MinimoNoSujeto = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MinimoRetencion = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    UsaEscala = table.Column<bool>(type: "bit", nullable: false),
                    Activo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptosRetencion", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConceptosRetencion_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExclusionesRetencion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProveedorId = table.Column<int>(type: "int", nullable: false),
                    Impuesto = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Porcentaje = table.Column<decimal>(type: "decimal(9,4)", nullable: false),
                    VigenciaDesde = table.Column<DateOnly>(type: "date", nullable: false),
                    VigenciaHasta = table.Column<DateOnly>(type: "date", nullable: false),
                    NumeroCertificado = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExclusionesRetencion", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExclusionesRetencion_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExclusionesRetencion_Proveedores_ProveedorId",
                        column: x => x.ProveedorId,
                        principalTable: "Proveedores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrdenesPago",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    ProveedorId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalMedios = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TotalRetenciones = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Saldo = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Observaciones = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FechaAnulacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MotivoAnulacion = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenesPago", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrdenesPago_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdenesPago_Proveedores_ProveedorId",
                        column: x => x.ProveedorId,
                        principalTable: "Proveedores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AcumuladosRetencion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProveedorId = table.Column<int>(type: "int", nullable: false),
                    ConceptoRetencionId = table.Column<int>(type: "int", nullable: false),
                    Periodo = table.Column<int>(type: "int", nullable: false),
                    BaseAcumulada = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    RetenidoAcumulado = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcumuladosRetencion", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AcumuladosRetencion_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AcumuladosRetencion_ConceptosRetencion_ConceptoRetencionId",
                        column: x => x.ConceptoRetencionId,
                        principalTable: "ConceptosRetencion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AcumuladosRetencion_Proveedores_ProveedorId",
                        column: x => x.ProveedorId,
                        principalTable: "Proveedores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ComprobantesProveedor",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProveedorId = table.Column<int>(type: "int", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Letra = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    PuntoVenta = table.Column<int>(type: "int", nullable: false),
                    Numero = table.Column<long>(type: "bigint", nullable: false),
                    FechaEmision = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FechaContable = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FechaVencimiento = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NetoGravado = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    NoGravado = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Exento = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TotalIva = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TotalTributos = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Saldo = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CompraId = table.Column<int>(type: "int", nullable: true),
                    ConceptoGananciasId = table.Column<int>(type: "int", nullable: true),
                    Observaciones = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FechaAnulacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MotivoAnulacion = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComprobantesProveedor", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComprobantesProveedor_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ComprobantesProveedor_Compras_CompraId",
                        column: x => x.CompraId,
                        principalTable: "Compras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ComprobantesProveedor_ConceptosRetencion_ConceptoGananciasId",
                        column: x => x.ConceptoGananciasId,
                        principalTable: "ConceptosRetencion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ComprobantesProveedor_Proveedores_ProveedorId",
                        column: x => x.ProveedorId,
                        principalTable: "Proveedores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EscalasRetencion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConceptoRetencionId = table.Column<int>(type: "int", nullable: false),
                    Desde = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Hasta = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    ImporteFijo = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Porcentaje = table.Column<decimal>(type: "decimal(9,4)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EscalasRetencion", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EscalasRetencion_ConceptosRetencion_ConceptoRetencionId",
                        column: x => x.ConceptoRetencionId,
                        principalTable: "ConceptosRetencion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrdenesPagoMedios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrdenPagoId = table.Column<int>(type: "int", nullable: false),
                    Medio = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Referencia = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Banco = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    NumeroCheque = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    FechaEmisionCheque = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FechaPagoCheque = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenesPagoMedios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrdenesPagoMedios_OrdenesPago_OrdenPagoId",
                        column: x => x.OrdenPagoId,
                        principalTable: "OrdenesPago",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrdenesPagoRetenciones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrdenPagoId = table.Column<int>(type: "int", nullable: false),
                    ConceptoRetencionId = table.Column<int>(type: "int", nullable: false),
                    NumeroCertificado = table.Column<int>(type: "int", nullable: true),
                    BasePago = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BaseAcumuladaAnterior = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    RetenidoAnterior = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MinimoNoSujeto = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Alicuota = table.Column<decimal>(type: "decimal(9,4)", nullable: false),
                    PorcentajeExclusion = table.Column<decimal>(type: "decimal(9,4)", nullable: false),
                    Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenesPagoRetenciones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrdenesPagoRetenciones_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdenesPagoRetenciones_ConceptosRetencion_ConceptoRetencionId",
                        column: x => x.ConceptoRetencionId,
                        principalTable: "ConceptosRetencion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdenesPagoRetenciones_OrdenesPago_OrdenPagoId",
                        column: x => x.OrdenPagoId,
                        principalTable: "OrdenesPago",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ComprobantesProveedorIva",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ComprobanteProveedorId = table.Column<int>(type: "int", nullable: false),
                    Alicuota = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    BaseImponible = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComprobantesProveedorIva", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComprobantesProveedorIva_ComprobantesProveedor_ComprobanteProveedorId",
                        column: x => x.ComprobanteProveedorId,
                        principalTable: "ComprobantesProveedor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ComprobantesProveedorTributo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ComprobanteProveedorId = table.Column<int>(type: "int", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Jurisdiccion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BaseImponible = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Alicuota = table.Column<decimal>(type: "decimal(9,4)", nullable: false),
                    Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComprobantesProveedorTributo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComprobantesProveedorTributo_ComprobantesProveedor_ComprobanteProveedorId",
                        column: x => x.ComprobanteProveedorId,
                        principalTable: "ComprobantesProveedor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ImputacionesProveedor",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ComprobanteDebitoId = table.Column<int>(type: "int", nullable: false),
                    OrdenPagoId = table.Column<int>(type: "int", nullable: true),
                    ComprobanteCreditoId = table.Column<int>(type: "int", nullable: true),
                    Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImputacionesProveedor", x => x.Id);
                    table.CheckConstraint("CK_ImputacionesProveedor_UnCredito", "(OrdenPagoId IS NOT NULL AND ComprobanteCreditoId IS NULL) OR (OrdenPagoId IS NULL AND ComprobanteCreditoId IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ImputacionesProveedor_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImputacionesProveedor_ComprobantesProveedor_ComprobanteCreditoId",
                        column: x => x.ComprobanteCreditoId,
                        principalTable: "ComprobantesProveedor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImputacionesProveedor_ComprobantesProveedor_ComprobanteDebitoId",
                        column: x => x.ComprobanteDebitoId,
                        principalTable: "ComprobantesProveedor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImputacionesProveedor_OrdenesPago_OrdenPagoId",
                        column: x => x.OrdenPagoId,
                        principalTable: "OrdenesPago",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Proveedores_ConceptoGananciasId",
                table: "Proveedores",
                column: "ConceptoGananciasId");

            migrationBuilder.CreateIndex(
                name: "IX_AcumuladosRetencion_ClienteId_ProveedorId_ConceptoRetencionId_Periodo",
                table: "AcumuladosRetencion",
                columns: new[] { "ClienteId", "ProveedorId", "ConceptoRetencionId", "Periodo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AcumuladosRetencion_ConceptoRetencionId",
                table: "AcumuladosRetencion",
                column: "ConceptoRetencionId");

            migrationBuilder.CreateIndex(
                name: "IX_AcumuladosRetencion_ProveedorId",
                table: "AcumuladosRetencion",
                column: "ProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesProveedor_ClienteId_FechaContable",
                table: "ComprobantesProveedor",
                columns: new[] { "ClienteId", "FechaContable" });

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesProveedor_ClienteId_ProveedorId_FechaEmision",
                table: "ComprobantesProveedor",
                columns: new[] { "ClienteId", "ProveedorId", "FechaEmision" });

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesProveedor_ClienteId_ProveedorId_Tipo_Letra_PuntoVenta_Numero",
                table: "ComprobantesProveedor",
                columns: new[] { "ClienteId", "ProveedorId", "Tipo", "Letra", "PuntoVenta", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesProveedor_CompraId",
                table: "ComprobantesProveedor",
                column: "CompraId",
                unique: true,
                filter: "[CompraId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesProveedor_ConceptoGananciasId",
                table: "ComprobantesProveedor",
                column: "ConceptoGananciasId");

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesProveedor_ProveedorId",
                table: "ComprobantesProveedor",
                column: "ProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesProveedorIva_ComprobanteProveedorId",
                table: "ComprobantesProveedorIva",
                column: "ComprobanteProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesProveedorTributo_ComprobanteProveedorId",
                table: "ComprobantesProveedorTributo",
                column: "ComprobanteProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_ConceptosRetencion_ClienteId_Impuesto_Codigo_Jurisdiccion",
                table: "ConceptosRetencion",
                columns: new[] { "ClienteId", "Impuesto", "Codigo", "Jurisdiccion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EscalasRetencion_ConceptoRetencionId",
                table: "EscalasRetencion",
                column: "ConceptoRetencionId");

            migrationBuilder.CreateIndex(
                name: "IX_ExclusionesRetencion_ClienteId_ProveedorId_Impuesto_VigenciaDesde",
                table: "ExclusionesRetencion",
                columns: new[] { "ClienteId", "ProveedorId", "Impuesto", "VigenciaDesde" });

            migrationBuilder.CreateIndex(
                name: "IX_ExclusionesRetencion_ProveedorId",
                table: "ExclusionesRetencion",
                column: "ProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_ImputacionesProveedor_ClienteId",
                table: "ImputacionesProveedor",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_ImputacionesProveedor_ComprobanteCreditoId",
                table: "ImputacionesProveedor",
                column: "ComprobanteCreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_ImputacionesProveedor_ComprobanteDebitoId",
                table: "ImputacionesProveedor",
                column: "ComprobanteDebitoId");

            migrationBuilder.CreateIndex(
                name: "IX_ImputacionesProveedor_OrdenPagoId",
                table: "ImputacionesProveedor",
                column: "OrdenPagoId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesPago_ClienteId_Fecha",
                table: "OrdenesPago",
                columns: new[] { "ClienteId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesPago_ClienteId_Numero",
                table: "OrdenesPago",
                columns: new[] { "ClienteId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesPago_ClienteId_ProveedorId_Fecha",
                table: "OrdenesPago",
                columns: new[] { "ClienteId", "ProveedorId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesPago_ProveedorId",
                table: "OrdenesPago",
                column: "ProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesPagoMedios_OrdenPagoId",
                table: "OrdenesPagoMedios",
                column: "OrdenPagoId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesPagoRetenciones_ClienteId_NumeroCertificado",
                table: "OrdenesPagoRetenciones",
                columns: new[] { "ClienteId", "NumeroCertificado" },
                unique: true,
                filter: "[NumeroCertificado] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesPagoRetenciones_ConceptoRetencionId",
                table: "OrdenesPagoRetenciones",
                column: "ConceptoRetencionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesPagoRetenciones_OrdenPagoId",
                table: "OrdenesPagoRetenciones",
                column: "OrdenPagoId");

            migrationBuilder.AddForeignKey(
                name: "FK_Proveedores_ConceptosRetencion_ConceptoGananciasId",
                table: "Proveedores",
                column: "ConceptoGananciasId",
                principalTable: "ConceptosRetencion",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Proveedores_ConceptosRetencion_ConceptoGananciasId",
                table: "Proveedores");

            migrationBuilder.DropTable(
                name: "AcumuladosRetencion");

            migrationBuilder.DropTable(
                name: "ComprobantesProveedorIva");

            migrationBuilder.DropTable(
                name: "ComprobantesProveedorTributo");

            migrationBuilder.DropTable(
                name: "EscalasRetencion");

            migrationBuilder.DropTable(
                name: "ExclusionesRetencion");

            migrationBuilder.DropTable(
                name: "ImputacionesProveedor");

            migrationBuilder.DropTable(
                name: "OrdenesPagoMedios");

            migrationBuilder.DropTable(
                name: "OrdenesPagoRetenciones");

            migrationBuilder.DropTable(
                name: "ComprobantesProveedor");

            migrationBuilder.DropTable(
                name: "OrdenesPago");

            migrationBuilder.DropTable(
                name: "ConceptosRetencion");

            migrationBuilder.DropIndex(
                name: "IX_Proveedores_ConceptoGananciasId",
                table: "Proveedores");

            migrationBuilder.DropColumn(
                name: "ConceptoGananciasId",
                table: "Proveedores");

            migrationBuilder.DropColumn(
                name: "CondicionIva",
                table: "Proveedores");

            migrationBuilder.DropColumn(
                name: "Domicilio",
                table: "Proveedores");

            migrationBuilder.DropColumn(
                name: "InscriptoGanancias",
                table: "Proveedores");

            migrationBuilder.DropColumn(
                name: "RazonSocial",
                table: "Proveedores");

            migrationBuilder.DropColumn(
                name: "CondicionIva",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "Cuit",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "RazonSocial",
                table: "Clientes");
        }
    }
}
