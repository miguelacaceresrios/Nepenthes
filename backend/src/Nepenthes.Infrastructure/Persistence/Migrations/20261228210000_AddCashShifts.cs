using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nepenthes.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCashShifts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(name: "CashShiftId", table: "Sales", type: "int", nullable: true);

            migrationBuilder.CreateTable(
                name: "CashShifts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                    CashierId = table.Column<int>(type: "int", nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OpeningAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExpectedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SalesCount = table.Column<int>(type: "int", nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedByUserId = table.Column<int>(type: "int", nullable: true),
                    CountedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashShifts", x => x.Id);
                    table.CheckConstraint("CK_CashShifts_Amounts", "[OpeningAmount] >= 0 AND [ExpectedAmount] >= 0 AND [SalesCount] >= 0");
                    table.CheckConstraint("CK_CashShifts_CloseData", "[ClosedAt] IS NULL OR ([ClosedByUserId] IS NOT NULL AND [CountedAmount] IS NOT NULL)");
                    table.ForeignKey("FK_CashShifts_Users_CashierId", x => x.CashierId, "Users", "Id", onDelete: ReferentialAction.Restrict);
                    table.ForeignKey("FK_CashShifts_Users_ClosedByUserId", x => x.ClosedByUserId, "Users", "Id", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashMovements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                    CashShiftId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    SaleId = table.Column<int>(type: "int", nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashMovements", x => x.Id);
                    table.CheckConstraint("CK_CashMovements_Amount", "[Amount] > 0");
                    table.ForeignKey("FK_CashMovements_CashShifts_CashShiftId", x => x.CashShiftId, "CashShifts", "Id", onDelete: ReferentialAction.Restrict);
                    table.ForeignKey("FK_CashMovements_Sales_SaleId", x => x.SaleId, "Sales", "Id", onDelete: ReferentialAction.Restrict);
                    table.ForeignKey("FK_CashMovements_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(name: "IX_Sales_CashShiftId", table: "Sales", column: "CashShiftId");
            migrationBuilder.CreateIndex(name: "IX_CashShifts_CashierId", table: "CashShifts", column: "CashierId", unique: true, filter: "[ClosedAt] IS NULL");
            migrationBuilder.CreateIndex(name: "IX_CashShifts_CashierId_OpenedAt", table: "CashShifts", columns: new[] { "CashierId", "OpenedAt" });
            migrationBuilder.CreateIndex(name: "IX_CashShifts_ClosedByUserId", table: "CashShifts", column: "ClosedByUserId");
            migrationBuilder.CreateIndex(name: "IX_CashShifts_OpenedAt", table: "CashShifts", column: "OpenedAt");
            migrationBuilder.CreateIndex(name: "IX_CashMovements_CashShiftId", table: "CashMovements", column: "CashShiftId");
            migrationBuilder.CreateIndex(name: "IX_CashMovements_SaleId", table: "CashMovements", column: "SaleId");
            migrationBuilder.CreateIndex(name: "IX_CashMovements_UserId", table: "CashMovements", column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Sales_CashShifts_CashShiftId",
                table: "Sales",
                column: "CashShiftId",
                principalTable: "CashShifts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_Sales_CashShifts_CashShiftId", table: "Sales");
            migrationBuilder.DropTable(name: "CashMovements");
            migrationBuilder.DropTable(name: "CashShifts");
            migrationBuilder.DropIndex(name: "IX_Sales_CashShiftId", table: "Sales");
            migrationBuilder.DropColumn(name: "CashShiftId", table: "Sales");
        }
    }
}
