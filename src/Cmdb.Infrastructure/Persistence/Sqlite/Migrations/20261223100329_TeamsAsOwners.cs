using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cmdb.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class TeamsAsOwners : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Owner",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "Owner",
                table: "Applications");

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerId",
                table: "VirtualMachines",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerId",
                table: "Applications",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Teams",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Teams", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VirtualMachines_OwnerId",
                table: "VirtualMachines",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Applications_OwnerId",
                table: "Applications",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Teams_NormalizedName",
                table: "Teams",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Applications_Teams_OwnerId",
                table: "Applications",
                column: "OwnerId",
                principalTable: "Teams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VirtualMachines_Teams_OwnerId",
                table: "VirtualMachines",
                column: "OwnerId",
                principalTable: "Teams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Teams is dropped before the columns that refer to it are, so clear them first.
            migrationBuilder.Sql("UPDATE VirtualMachines SET OwnerId = NULL;");
            migrationBuilder.Sql("UPDATE Applications SET OwnerId = NULL;");

            migrationBuilder.DropForeignKey(
                name: "FK_Applications_Teams_OwnerId",
                table: "Applications");

            migrationBuilder.DropForeignKey(
                name: "FK_VirtualMachines_Teams_OwnerId",
                table: "VirtualMachines");

            migrationBuilder.DropTable(
                name: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_VirtualMachines_OwnerId",
                table: "VirtualMachines");

            migrationBuilder.DropIndex(
                name: "IX_Applications_OwnerId",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "VirtualMachines");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "Applications");

            migrationBuilder.AddColumn<string>(
                name: "Owner",
                table: "VirtualMachines",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Owner",
                table: "Applications",
                type: "TEXT",
                maxLength: 200,
                nullable: true);
        }
    }
}
