using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    /// <summary>
    /// HU-002 Fase 4 — coluna `payload` (nullable, varchar(256)) em notifications: conteúdo
    /// do outbox (ADR-0009 item 9, "a notificação guarda um instantâneo do conteúdo").
    /// Guarda só a capacidade de link de recuperação — o valor CRU de uso único que o
    /// ADR-0007 item 6 proíbe na tabela password_reset_tokens (lá vive apenas o hash,
    /// ux/token_hash intocados). A capacidade expira junto do token (≤30min, verificado no
    /// envio contra ck_password_reset_tokens_window) e é limpa pela aplicação quando o
    /// e-mail sai. Nullable: eventos de central/lembrete (HU-011) não carregam capacidade.
    /// Sem dado clínico jamais (Premissa VI). DER §4.1 atualizado via blueprint no
    /// fechamento (sinalizado em memory.md).
    /// </summary>
    public partial class NotificationOutboxPayload : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "payload",
                table: "notifications",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "payload",
                table: "notifications");
        }
    }
}
