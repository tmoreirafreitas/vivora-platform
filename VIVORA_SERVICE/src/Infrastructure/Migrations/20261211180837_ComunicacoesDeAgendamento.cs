using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ComunicacoesDeAgendamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Comunicações de agendamento (DER §4.1): a notificação passa a carregar a consulta
            // de origem; o CHECK de eventos já cobre os quatro eventos de consulta desde a baseline.
            migrationBuilder.AddColumn<Guid>(
                name: "appointment_id",
                table: "notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_notifications_appointment",
                table: "notifications",
                column: "appointment_id",
                filter: "appointment_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_notifications_once_per_event",
                table: "notifications",
                columns: new[] { "event", "appointment_id", "recipient_user_id", "channel" },
                unique: true,
                filter: "appointment_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_appointments",
                table: "notifications",
                column: "appointment_id",
                principalTable: "appointments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_notifications_appointments",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notifications_appointment",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ux_notifications_once_per_event",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "appointment_id",
                table: "notifications");
        }
    }
}
