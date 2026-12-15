using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BuscaDeProfissionais : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Busca por localidade (HU-006): full-text search por token, insensível a
            // acento (ADR-0015). Extensão, configuração de texto e índice GIN entram
            // como SQL explícito — o provedor não expõe configuração de texto no modelo;
            // a consulta continua traduzida pelo EF Core.
            migrationBuilder.Sql(
                "CREATE EXTENSION IF NOT EXISTS unaccent;");
            migrationBuilder.Sql(
                "CREATE TEXT SEARCH CONFIGURATION vivora_busca_pt (COPY = portuguese);");
            migrationBuilder.Sql(
                "ALTER TEXT SEARCH CONFIGURATION vivora_busca_pt " +
                "ALTER MAPPING FOR asciiword, word, hword, hword_part " +
                "WITH unaccent, portuguese_stem;");
            migrationBuilder.Sql(
                "CREATE INDEX ix_professional_locations_city_fts " +
                "ON professional_locations USING gin " +
                "(to_tsvector('vivora_busca_pt', city || ' ' || coalesce(region, '')));");

            migrationBuilder.CreateIndex(
                name: "ix_professional_credentialing_approved",
                table: "professional_credentialing",
                column: "professional_id",
                filter: "credentialing_status = 'approved'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "DROP INDEX IF EXISTS public.ix_professional_locations_city_fts;");
            migrationBuilder.Sql(
                "DROP TEXT SEARCH CONFIGURATION IF EXISTS vivora_busca_pt;");
            migrationBuilder.Sql(
                "DROP EXTENSION IF EXISTS unaccent;");

            migrationBuilder.DropIndex(
                name: "ix_professional_credentialing_approved",
                table: "professional_credentialing");
        }
    }
}
