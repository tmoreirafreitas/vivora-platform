using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    /// <summary>
    /// HU-004 — local único de atendimento do profissional (DER §1.6): tabela
    /// professional_locations com UNIQUE por profissional (um único local), cidade
    /// obrigatória garantida pelo CHECK nomeado ck_professional_locations_city_not_blank
    /// (SQL explícito — o EF Core não expõe CHECK nomeado via Fluent) e o índice
    /// ix_professional_locations_city que sustenta o refinamento da busca (HU-006).
    /// </summary>
    public partial class PerfilPublicoDoProfissional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "professional_locations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    address = table.Column<string>(type: "text", nullable: true),
                    city = table.Column<string>(type: "text", nullable: false),
                    region = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_professional_locations", x => x.id);
                    table.ForeignKey(
                        name: "fk_professional_locations_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_professional_locations_city",
                table: "professional_locations",
                columns: new[] { "city", "region" });

            migrationBuilder.CreateIndex(
                name: "ux_professional_locations_professional",
                table: "professional_locations",
                column: "professional_id",
                unique: true);

            // Cidade não vazia nem só espaços (DER §1.6): a rede de segurança no banco
            // além da validação da borda e da invariante da entidade.
            migrationBuilder.AddCheckConstraint(
                name: "ck_professional_locations_city_not_blank",
                table: "professional_locations",
                sql: "btrim(city) <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_professional_locations_city_not_blank",
                table: "professional_locations");

            migrationBuilder.DropTable(
                name: "professional_locations");
        }
    }
}
