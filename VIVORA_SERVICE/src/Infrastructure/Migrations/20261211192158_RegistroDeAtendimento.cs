using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RegistroDeAtendimento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "clinical_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    appointment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    content = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_clinical_notes", x => x.id);
                    table.ForeignKey(
                        name: "fk_clinical_notes_appointments",
                        column: x => x.appointment_id,
                        principalTable: "appointments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_clinical_notes_patients",
                        column: x => x.patient_id,
                        principalTable: "patients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_clinical_notes_professionals",
                        column: x => x.professional_id,
                        principalTable: "professionals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_clinical_notes_patient_created",
                table: "clinical_notes",
                columns: new[] { "patient_id", "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_clinical_notes_professional",
                table: "clinical_notes",
                column: "professional_id");

            migrationBuilder.CreateIndex(
                name: "ux_clinical_notes_appointment",
                table: "clinical_notes",
                column: "appointment_id",
                unique: true);

            // DER §3.1: o banco recusa conteúdo em branco mesmo fora da aplicação.
            migrationBuilder.AddCheckConstraint(
                name: "ck_clinical_notes_content_not_blank",
                table: "clinical_notes",
                sql: "btrim(content) <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "clinical_notes");
        }
    }
}
