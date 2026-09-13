using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymDrinks.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// El número de venta visible (V-000123) es el Id de la tabla. Sin esto, SQL Server salta hasta 1000 valores
    /// de IDENTITY tras cada reinicio del servicio y la numeración de tickets tendría huecos grandes.
    /// </summary>
    public partial class DisableIdentityCache : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER DATABASE SCOPED CONFIGURATION SET IDENTITY_CACHE = OFF;", suppressTransaction: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER DATABASE SCOPED CONFIGURATION SET IDENTITY_CACHE = ON;", suppressTransaction: true);
        }
    }
}
