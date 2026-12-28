using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nepenthes.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSaleRequestId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RequestId",
                table: "Sales",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sales_RequestId",
                table: "Sales",
                column: "RequestId",
                unique: true,
                filter: "[RequestId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Sales_RequestId",
                table: "Sales");

            migrationBuilder.DropColumn(
                name: "RequestId",
                table: "Sales");
        }
    }
}
