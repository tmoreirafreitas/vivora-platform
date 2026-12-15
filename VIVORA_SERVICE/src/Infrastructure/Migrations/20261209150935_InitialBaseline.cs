using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialBaseline : Migration
    {
        // Baseline do schema (decisão do usuário: tabelas entram por HU/fatia vertical).
        // Único conteúdo: extensão exigida pelas constraints EXCLUDE USING gist do ADR-0005,
        // criada por migration do app — nunca por init script (ADR-0012 item 2: migration é a
        // fonte única do schema, a mesma em dev, teste e produção).
        // IF NOT EXISTS porque a imagem do container de dev pode trazê-la disponível; em um
        // banco vazio (Testcontainers) a criação é real e validada a cada suíte (ADR-0011).
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");
        }

        // Rollback simétrico; aceitável porque nada neste projeto depende de gist ainda.
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP EXTENSION IF EXISTS btree_gist;");
        }
    }
}
