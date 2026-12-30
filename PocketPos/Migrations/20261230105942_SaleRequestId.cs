using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PocketPos.Migrations
{
    /// <inheritdoc />
    public partial class SaleRequestId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SaleRequestId",
                table: "Orders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_SaleRequestId",
                table: "Orders",
                column: "SaleRequestId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_SaleRequestId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "SaleRequestId",
                table: "Orders");
        }
    }
}
