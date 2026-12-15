using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PatiRota.Data.Migrations
{
    /// <inheritdoc />
    public partial class UpdateClinicWordmark : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Clinic" SET "Name" = 'PatiROta Veteriner Kliniği'
                WHERE "Id" = 1 AND "Name" = 'PatiRota Veteriner Kliniği';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Clinic" SET "Name" = 'PatiRota Veteriner Kliniği'
                WHERE "Id" = 1 AND "Name" = 'PatiROta Veteriner Kliniği';
                """);
        }
    }
}
