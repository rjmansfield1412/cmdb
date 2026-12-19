using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cmdb.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AvailabilityZones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvailabilityZones", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OsCatalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Family = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Vendor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Edition = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    MajorVersion = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    MinorVersion = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    EolDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    NormalizedKey = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OsCatalog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductCatalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Vendor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    NormalizedKey = table.Column<string>(type: "TEXT", maxLength: 320, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductCatalog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VirtualMachines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 63, nullable: false),
                    AvailabilityZoneId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Environment = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    OperatingSystemId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OperatingSystemBuild = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Owner = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 63, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VirtualMachines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VirtualMachines_AvailabilityZones_AvailabilityZoneId",
                        column: x => x.AvailabilityZoneId,
                        principalTable: "AvailabilityZones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VirtualMachines_OsCatalog_OperatingSystemId",
                        column: x => x.OperatingSystemId,
                        principalTable: "OsCatalog",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InstalledSoftware",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Version = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    InstallPath = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                    NormalizedVersion = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    VirtualMachineId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstalledSoftware", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InstalledSoftware_ProductCatalog_ProductId",
                        column: x => x.ProductId,
                        principalTable: "ProductCatalog",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InstalledSoftware_VirtualMachines_VirtualMachineId",
                        column: x => x.VirtualMachineId,
                        principalTable: "VirtualMachines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityZones_NormalizedName",
                table: "AvailabilityZones",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InstalledSoftware_ProductId",
                table: "InstalledSoftware",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_InstalledSoftware_VirtualMachineId_ProductId_NormalizedVersion",
                table: "InstalledSoftware",
                columns: new[] { "VirtualMachineId", "ProductId", "NormalizedVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OsCatalog_NormalizedKey",
                table: "OsCatalog",
                column: "NormalizedKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductCatalog_Name",
                table: "ProductCatalog",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_ProductCatalog_NormalizedKey",
                table: "ProductCatalog",
                column: "NormalizedKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VirtualMachines_AvailabilityZoneId",
                table: "VirtualMachines",
                column: "AvailabilityZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_VirtualMachines_NormalizedName",
                table: "VirtualMachines",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VirtualMachines_OperatingSystemId",
                table: "VirtualMachines",
                column: "OperatingSystemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InstalledSoftware");

            migrationBuilder.DropTable(
                name: "ProductCatalog");

            migrationBuilder.DropTable(
                name: "VirtualMachines");

            migrationBuilder.DropTable(
                name: "AvailabilityZones");

            migrationBuilder.DropTable(
                name: "OsCatalog");
        }
    }
}
