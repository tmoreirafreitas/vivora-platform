using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AgendarConsulta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "appointments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false, defaultValue: "scheduled"),
                    cancelled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_appointments", x => x.id);
                    table.ForeignKey(
                        name: "fk_appointments_cancelled_by_users",
                        column: x => x.cancelled_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_appointments_patients",
                        column: x => x.patient_id,
                        principalTable: "patients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_appointments_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "care_links",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_care_links", x => x.id);
                    table.ForeignKey(
                        name: "fk_care_links_patients",
                        column: x => x.patient_id,
                        principalTable: "patients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_care_links_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_appointments_cancelled_by",
                table: "appointments",
                column: "cancelled_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_appointments_patient_starts",
                table: "appointments",
                columns: new[] { "patient_id", "starts_at" });

            migrationBuilder.CreateIndex(
                name: "ix_appointments_professional_starts",
                table: "appointments",
                columns: new[] { "professional_id", "starts_at" });

            migrationBuilder.CreateIndex(
                name: "ix_appointments_reminder_window",
                table: "appointments",
                column: "starts_at",
                filter: "status = 'scheduled'");

            migrationBuilder.CreateIndex(
                name: "ix_care_links_professional",
                table: "care_links",
                columns: new[] { "professional_id", "patient_id" });

            migrationBuilder.CreateIndex(
                name: "ux_care_links_pair",
                table: "care_links",
                columns: new[] { "patient_id", "professional_id" },
                unique: true);

            // ── CHECKs nomeados do DER (§2.4) ─────────────────────────────────────
            // Intervalo absoluto não vazio e duração congelada positiva: a consulta é um
            // intervalo, nunca um instante solto nem uma duração decorativa.
            migrationBuilder.AddCheckConstraint(
                name: "ck_appointments_range",
                table: "appointments",
                sql: "ends_at > starts_at");

            migrationBuilder.AddCheckConstraint(
                name: "ck_appointments_duration",
                table: "appointments",
                sql: "duration_minutes > 0");

            // O status é um dos três estados do ciclo da consulta (DER §2.4).
            migrationBuilder.AddCheckConstraint(
                name: "ck_appointments_status",
                table: "appointments",
                sql: "status IN ('scheduled', 'cancelled', 'completed')");

            // Cancelar/concluir são atos com autor e instante: linha sem o par é inválida,
            // nunca um estado a meio caminho que a aplicação precise adivinhar.
            migrationBuilder.AddCheckConstraint(
                name: "ck_appointments_cancellation_pair",
                table: "appointments",
                sql: "status <> 'cancelled' OR (cancelled_by_user_id IS NOT NULL AND cancelled_at IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_appointments_completed_pair",
                table: "appointments",
                sql: "status <> 'completed' OR completed_at IS NOT NULL");

            // ── Não-conflito de agenda no banco (DER §5, ADR-0005) ─────────────────
            // O PostgreSQL não aceita predicado WHERE em EXCLUDE: a coluna gerada carrega
            // o tstzrange '[)' só enquanto a consulta está de pé (scheduled); cancelada ou
            // concluída, produz NULL — e uma EXCLUDE sobre NULL nunca conflita, liberando
            // o horário sem apagar a linha nem o histórico. Gerada, nunca escrita à mão:
            // não há como divergir do status.
            migrationBuilder.Sql(
                """
                ALTER TABLE appointments
                    ADD COLUMN active_range tstzrange
                    GENERATED ALWAYS AS (
                        CASE WHEN status = 'scheduled'
                             THEN tstzrange(starts_at, ends_at, '[)')
                        END
                    ) STORED
                """);

            // Por profissional: dois pacientes nunca ocupam o mesmo horário do mesmo
            // profissional — a disputa de HU-008 resolve aqui, no instante da escrita.
            migrationBuilder.Sql(
                """
                ALTER TABLE appointments
                    ADD CONSTRAINT ex_appointments_no_overlap_professional
                    EXCLUDE USING gist (
                        professional_id WITH =,
                        active_range    WITH &&
                    )
                """);

            // Por paciente: o próprio paciente não tem consultas sobrepostas, nem com
            // profissionais diferentes (HU-008 AC3).
            migrationBuilder.Sql(
                """
                ALTER TABLE appointments
                    ADD CONSTRAINT ex_appointments_no_overlap_patient
                    EXCLUDE USING gist (
                        patient_id      WITH =,
                        active_range    WITH &&
                    )
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "appointments");

            migrationBuilder.DropTable(
                name: "care_links");
        }
    }
}
