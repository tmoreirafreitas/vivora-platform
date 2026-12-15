using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    /// <summary>
    /// HU-003 — profissionais, catálogo e credenciamento (DER §1.2, §1.3, §1.4, §1.5, §1.7):
    /// âncora professionals 1:1 com users (timezone IANA, default America/Sao_Paulo), tabela
    /// specialties com o seed do catálogo inicial aprovado (12 especialidades; ampliações por
    /// migration nova), credenciamento com status pending por padrão e histórico de envios.
    /// Os CHECKs nomeados do DER entram como operações explícitas (o EF Core não os expõe via
    /// Fluent) e o índice ix_credentialing_submissions_professional é criado à mão porque a
    /// segunda chamada a HasIndex sobre as mesmas colunas sobrescreveria a primeira no modelo
    /// — mesmo precedente da migration baseline em password_reset_tokens. Sem unicidade de
    /// (conselho, registro) nesta HU: decisão registrada do usuário (pendência P2 do DER).
    /// </summary>
    public partial class ProfissionaisECatalogo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "professionals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    timezone = table.Column<string>(type: "text", nullable: false, defaultValue: "America/Sao_Paulo"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_professionals", x => x.id);
                    table.ForeignKey(
                        name: "fk_professionals_users",
                        column: x => x.id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "specialties",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    code = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_specialties", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "credentialing_submissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_credentialing_submissions", x => x.id);
                    table.ForeignKey(
                        name: "fk_credentialing_submissions_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "professional_credentialing",
                columns: table => new
                {
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    council_name = table.Column<string>(type: "text", nullable: false),
                    council_registration = table.Column<string>(type: "text", nullable: false),
                    credentialing_status = table.Column<string>(type: "text", nullable: false, defaultValue: "pending"),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_professional_credentialing", x => x.professional_id);
                    table.ForeignKey(
                        name: "fk_professional_credentialing_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "professional_specialties",
                columns: table => new
                {
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    specialty_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_professional_specialties", x => new { x.professional_id, x.specialty_id });
                    table.ForeignKey(
                        name: "fk_professional_specialties_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_professional_specialties_specialties",
                        column: x => x.specialty_id,
                        principalTable: "specialties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "specialties",
                columns: new[] { "id", "active", "code", "created_at", "name" },
                values: new object[,]
                {
                    { new Guid("01930000-0000-7000-8000-000000000001"), true, "internal_medicine", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Clínica médica" },
                    { new Guid("01930000-0000-7000-8000-000000000002"), true, "cardiology", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Cardiologia" },
                    { new Guid("01930000-0000-7000-8000-000000000003"), true, "pediatrics", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Pediatria" },
                    { new Guid("01930000-0000-7000-8000-000000000004"), true, "gynecology_obstetrics", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Ginecologia e obstetrícia" },
                    { new Guid("01930000-0000-7000-8000-000000000005"), true, "dermatology", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Dermatologia" },
                    { new Guid("01930000-0000-7000-8000-000000000006"), true, "orthopedics", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Ortopedia" },
                    { new Guid("01930000-0000-7000-8000-000000000007"), true, "ophthalmology", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Oftalmologia" },
                    { new Guid("01930000-0000-7000-8000-000000000008"), true, "psychiatry", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Psiquiatria" },
                    { new Guid("01930000-0000-7000-8000-000000000009"), true, "neurology", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Neurologia" },
                    { new Guid("01930000-0000-7000-8000-00000000000a"), true, "endocrinology", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Endocrinologia" },
                    { new Guid("01930000-0000-7000-8000-00000000000b"), true, "gastroenterology", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Gastroenterologia" },
                    { new Guid("01930000-0000-7000-8000-00000000000c"), true, "urology", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Urologia" }
                });

            migrationBuilder.CreateIndex(
                name: "ux_credentialing_submissions_once",
                table: "credentialing_submissions",
                columns: new[] { "professional_id", "submitted_at" },
                unique: true,
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_professional_specialties_specialty",
                table: "professional_specialties",
                columns: new[] { "specialty_id", "professional_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_specialties_code",
                table: "specialties",
                column: "code",
                unique: true);

            // ix_credentialing_submissions_professional (DER §1.7): leitura do histórico do
            // profissional do mais recente para o mais antigo — criado à mão (ver resumo).
            migrationBuilder.CreateIndex(
                name: "ix_credentialing_submissions_professional",
                table: "credentialing_submissions",
                columns: new[] { "professional_id", "submitted_at" },
                descending: new[] { false, true });

            // ── CHECKs nomeados do DER ──────────────────────────────────────────────
            // Conselho e registro não podem ser vazios nem só espaços (HU-003 AC2 exige
            // presença; formato não validado — o CHECK é a rede de segurança no banco).
            migrationBuilder.AddCheckConstraint(
                name: "ck_professional_credentialing_council_not_blank",
                table: "professional_credentialing",
                sql: "btrim(council_name) <> '' AND btrim(council_registration) <> ''");

            // Status restrito ao ciclo de vida do credenciamento (DER §1.4): pending nasce
            // por padrão; approved/rejected são decisão do administrador (HU-005).
            migrationBuilder.AddCheckConstraint(
                name: "ck_professional_credentialing_status",
                table: "professional_credentialing",
                sql: "credentialing_status IN ('pending', 'approved', 'rejected')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "credentialing_submissions");

            migrationBuilder.DropTable(
                name: "professional_credentialing");

            migrationBuilder.DropTable(
                name: "professional_specialties");

            migrationBuilder.DropTable(
                name: "professionals");

            migrationBuilder.DropTable(
                name: "specialties");
        }
    }
}
