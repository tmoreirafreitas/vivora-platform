using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PedidoDeExames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exam_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exams_text = table.Column<string>(type: "text", nullable: false),
                    instructions_text = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    appointment_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_requests", x => x.id);
                    table.ForeignKey(
                        name: "fk_exam_requests_appointments",
                        column: x => x.appointment_id,
                        principalTable: "appointments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_exam_requests_patients",
                        column: x => x.patient_id,
                        principalTable: "patients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_exam_requests_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exam_requests_appointment",
                table: "exam_requests",
                column: "appointment_id",
                filter: "appointment_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_exam_requests_patient_created",
                table: "exam_requests",
                columns: new[] { "patient_id", "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_exam_requests_professional",
                table: "exam_requests",
                column: "professional_id");

            // DER §3.2: o banco recusa pedido sem exames mesmo fora da aplicação.
            migrationBuilder.AddCheckConstraint(
                name: "ck_exam_requests_exams_not_blank",
                table: "exam_requests",
                sql: "btrim(exams_text) <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exam_requests");
        }
    }
}
