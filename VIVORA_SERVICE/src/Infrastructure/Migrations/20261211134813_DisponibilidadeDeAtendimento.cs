using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DisponibilidadeDeAtendimento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "availability_exceptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exception_type = table.Column<string>(type: "text", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_availability_exceptions", x => x.id);
                    table.ForeignKey(
                        name: "fk_availability_exceptions_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "availability_settings",
                columns: table => new
                {
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    appointment_duration_minutes = table.Column<int>(type: "integer", nullable: false, defaultValue: 30),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_availability_settings", x => x.professional_id);
                    table.ForeignKey(
                        name: "fk_availability_settings_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "weekly_schedules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    weekday = table.Column<short>(type: "smallint", nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_weekly_schedules", x => x.id);
                    table.ForeignKey(
                        name: "fk_weekly_schedules_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_availability_exceptions_professional_starts",
                table: "availability_exceptions",
                columns: new[] { "professional_id", "starts_at" });

            migrationBuilder.CreateIndex(
                name: "ix_weekly_schedules_professional",
                table: "weekly_schedules",
                columns: new[] { "professional_id", "weekday" });

            // ── CHECKs nomeados do DER (§2.1–2.3) ─────────────────────────────────
            // A duração é grandeza física desta entrega: zero ou negativa não recorta
            // faixa nenhuma, e o teto de 480 mantém a grade em dia útil (HU-007 AC1).
            migrationBuilder.AddCheckConstraint(
                name: "ck_availability_settings_duration",
                table: "availability_settings",
                sql: "appointment_duration_minutes > 0 AND appointment_duration_minutes <= 480");

            // O dia é ISO-8601 (1 = segunda … 7 = domingo): a convenção vive no banco,
            // não só no código (DER §2.2).
            migrationBuilder.AddCheckConstraint(
                name: "ck_weekly_schedules_weekday",
                table: "weekly_schedules",
                sql: "weekday BETWEEN 1 AND 7");

            migrationBuilder.AddCheckConstraint(
                name: "ck_weekly_schedules_range",
                table: "weekly_schedules",
                sql: "end_time > start_time");

            // O tipo é ato do profissional: folga, feriado ou bloqueio manual (HU-007 AC2).
            migrationBuilder.AddCheckConstraint(
                name: "ck_availability_exceptions_type",
                table: "availability_exceptions",
                sql: "exception_type IN ('day_off', 'holiday', 'block')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_availability_exceptions_range",
                table: "availability_exceptions",
                sql: "ends_at > starts_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "availability_exceptions");

            migrationBuilder.DropTable(
                name: "availability_settings");

            migrationBuilder.DropTable(
                name: "weekly_schedules");
        }
    }
}
