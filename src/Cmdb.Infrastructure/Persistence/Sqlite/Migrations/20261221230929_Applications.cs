using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cmdb.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class Applications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExternalDomain",
                table: "AvailabilityZones",
                type: "TEXT",
                maxLength: 253,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Applications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    AvailabilityZoneId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Owner = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Applications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Applications_AvailabilityZones_AvailabilityZoneId",
                        column: x => x.AvailabilityZoneId,
                        principalTable: "AvailabilityZones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationComponents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ApplicationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationComponents_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApplicationComponents_ProductCatalog_ProductId",
                        column: x => x.ProductId,
                        principalTable: "ProductCatalog",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationDependencies",
                columns: table => new
                {
                    DependsOnId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationDependencies", x => new { x.ApplicationId, x.DependsOnId });
                    table.ForeignKey(
                        name: "FK_ApplicationDependencies_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApplicationDependencies_Applications_DependsOnId",
                        column: x => x.DependsOnId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewReasons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    At = table.Column<long>(type: "INTEGER", nullable: false),
                    By = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    What = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    ApplicationId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewReasons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReviewReasons_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Endpoints",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Url = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Exposure = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Environment = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    SiteName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    AvailabilityZoneId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ComponentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ExternalUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    NormalizedUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Endpoints", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Endpoints_ApplicationComponents_ComponentId",
                        column: x => x.ComponentId,
                        principalTable: "ApplicationComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Placements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    VirtualMachineId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InstalledSoftwareId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ComponentId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Placements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Placements_ApplicationComponents_ComponentId",
                        column: x => x.ComponentId,
                        principalTable: "ApplicationComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Placements_InstalledSoftware_InstalledSoftwareId",
                        column: x => x.InstalledSoftwareId,
                        principalTable: "InstalledSoftware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Placements_VirtualMachines_VirtualMachineId",
                        column: x => x.VirtualMachineId,
                        principalTable: "VirtualMachines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityZones_ExternalDomain",
                table: "AvailabilityZones",
                column: "ExternalDomain",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_ItemId",
                table: "AuditLog",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationComponents_ApplicationId_NormalizedName",
                table: "ApplicationComponents",
                columns: new[] { "ApplicationId", "NormalizedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationComponents_ProductId",
                table: "ApplicationComponents",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationDependencies_DependsOnId",
                table: "ApplicationDependencies",
                column: "DependsOnId");

            migrationBuilder.CreateIndex(
                name: "IX_Applications_AvailabilityZoneId_NormalizedName",
                table: "Applications",
                columns: new[] { "AvailabilityZoneId", "NormalizedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Endpoints_AvailabilityZoneId_Url",
                table: "Endpoints",
                columns: new[] { "AvailabilityZoneId", "Url" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Endpoints_ComponentId",
                table: "Endpoints",
                column: "ComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_Endpoints_ExternalUrl",
                table: "Endpoints",
                column: "ExternalUrl",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Placements_ComponentId_VirtualMachineId",
                table: "Placements",
                columns: new[] { "ComponentId", "VirtualMachineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Placements_InstalledSoftwareId",
                table: "Placements",
                column: "InstalledSoftwareId");

            migrationBuilder.CreateIndex(
                name: "IX_Placements_VirtualMachineId",
                table: "Placements",
                column: "VirtualMachineId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReasons_ApplicationId",
                table: "ReviewReasons",
                column: "ApplicationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationDependencies");

            migrationBuilder.DropTable(
                name: "Endpoints");

            migrationBuilder.DropTable(
                name: "Placements");

            migrationBuilder.DropTable(
                name: "ReviewReasons");

            migrationBuilder.DropTable(
                name: "ApplicationComponents");

            migrationBuilder.DropTable(
                name: "Applications");

            migrationBuilder.DropIndex(
                name: "IX_AvailabilityZones_ExternalDomain",
                table: "AvailabilityZones");

            migrationBuilder.DropIndex(
                name: "IX_AuditLog_ItemId",
                table: "AuditLog");

            migrationBuilder.DropColumn(
                name: "ExternalDomain",
                table: "AvailabilityZones");
        }
    }
}
