using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ValidacaoDeProfissionais : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "admins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admins", x => x.id);
                    table.ForeignKey(
                        name: "fk_admins_users",
                        column: x => x.id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "credentialing_reviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reviewer_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision = table.Column<string>(type: "text", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_credentialing_reviews", x => x.id);
                    table.ForeignKey(
                        name: "fk_credentialing_reviews_admins",
                        column: x => x.reviewer_admin_id,
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_credentialing_reviews_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_credentialing_reviews_professional",
                table: "credentialing_reviews",
                columns: new[] { "professional_id", "decided_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_credentialing_reviews_reviewer_admin_id",
                table: "credentialing_reviews",
                column: "reviewer_admin_id");

            // ── CHECKs nomeados do DER (§1.8) ───────────────────────────────────────
            // A decisão é ato do administrador: aprovar ou rejeitar um envio (HU-005).
            migrationBuilder.AddCheckConstraint(
                name: "ck_credentialing_reviews_decision",
                table: "credentialing_reviews",
                sql: "decision IN ('approved', 'rejected')");

            // Rejeição sem motivo é recusada pelo banco: o motivo é a comunicação ao
            // profissional do que corrigir para reenviar (HU-005 AC3).
            migrationBuilder.AddCheckConstraint(
                name: "ck_credentialing_reviews_rejection_reason",
                table: "credentialing_reviews",
                sql: "decision = 'approved' OR reason IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "credentialing_reviews");

            migrationBuilder.DropTable(
                name: "admins");
        }
    }
}
