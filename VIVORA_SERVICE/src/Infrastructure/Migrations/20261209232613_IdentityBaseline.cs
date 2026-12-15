using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vivora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class IdentityBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    email = table.Column<string>(type: "text", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    full_name = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    recipient_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    @event = table.Column<string>(name: "event", type: "text", nullable: false),
                    channel = table.Column<string>(type: "text", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    body = table.Column<string>(type: "text", nullable: true),
                    scheduled_for = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    delivery_status = table.Column<string>(type: "text", nullable: false, defaultValue: "pending"),
                    delivery_attempts = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_error = table.Column<string>(type: "text", nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notifications", x => x.id);
                    table.ForeignKey(
                        name: "fk_notifications_users",
                        column: x => x.recipient_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "password_reset_tokens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_password_reset_tokens", x => x.id);
                    table.ForeignKey(
                        name: "fk_password_reset_tokens_users",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "patients",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_patients", x => x.id);
                    table.ForeignKey(
                        name: "fk_patients_users",
                        column: x => x.id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "refresh_tokens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "text", nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    replaced_by_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refresh_tokens", x => x.id);
                    table.ForeignKey(
                        name: "fk_refresh_tokens_refresh_tokens",
                        column: x => x.replaced_by_id,
                        principalTable: "refresh_tokens",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_refresh_tokens_users",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_pending",
                table: "notifications",
                columns: new[] { "scheduled_for", "next_attempt_at" },
                filter: "delivery_status IN ('pending', 'failed')");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_recipient_created",
                table: "notifications",
                columns: new[] { "recipient_user_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_unread",
                table: "notifications",
                column: "recipient_user_id",
                filter: "channel = 'inbox' AND read_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_password_reset_tokens_open",
                table: "password_reset_tokens",
                column: "user_id",
                filter: "used_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_password_reset_tokens_token_hash",
                table: "password_reset_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_replaced_by_id",
                table: "refresh_tokens",
                column: "replaced_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_user",
                table: "refresh_tokens",
                columns: new[] { "user_id", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "ux_refresh_tokens_token_hash",
                table: "refresh_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_users_email",
                table: "users",
                column: "email",
                unique: true);

            // ix_password_reset_tokens_user (DER §1.10): o EF não expressa dois índices sobre a
            // mesma coluna via HasIndex — a segunda chamada sobrescreve a primeira — então o
            // índice simples entra aqui explicitamente; o parcial ix_password_reset_tokens_open
            // (WHERE used_at IS NULL) vem do mapeamento Fluent e já foi criado acima.
            migrationBuilder.CreateIndex(
                name: "ix_password_reset_tokens_user",
                table: "password_reset_tokens",
                column: "user_id");

            // ── CHECKs nomeados do DER ──────────────────────────────────────────────
            // O EF Core não expõe CHECK com nome via Fluent API, então os nomes do DER (que são
            // contrato — verificados pelos testes de integração, que assertam o nome na mensagem
            // de violação do Postgres) entram como operações explícitas desta migration.
            // Text + CHECK, nunca ENUM nativo (ADR-0004).

            // BCrypt (ADR-0007): hash bem formado tem >= 60 caracteres; o CHECK é a rede de
            // segurança contra seed ou corpo de erro mal formado (DER §1.1).
            migrationBuilder.AddCheckConstraint(
                name: "ck_users_password_hash_length",
                table: "users",
                sql: "length(password_hash) >= 60");

            // Nome de exibição dos três papéis não pode ser branco — vazio e só espaços (DER §1.1).
            migrationBuilder.AddCheckConstraint(
                name: "ck_users_full_name_not_blank",
                table: "users",
                sql: "btrim(full_name) <> ''");

            // Janela do refresh token: expiração estritamente após a emissão (DER §1.9).
            migrationBuilder.AddCheckConstraint(
                name: "ck_refresh_tokens_window",
                table: "refresh_tokens",
                sql: "expires_at > issued_at");

            // Janela do token de redefinição: expiração estritamente após a criação (DER §1.10).
            migrationBuilder.AddCheckConstraint(
                name: "ck_password_reset_tokens_window",
                table: "password_reset_tokens",
                sql: "expires_at > created_at");

            // GAP do DER sanado por HU-002 (sinalizado ao blueprint): a lista do DER §4.1 cobre
            // os eventos de agenda e credenciamento; a recuperação de acesso (ADR-0007/ADR-0009)
            // passa a gerar notificação a partir desta HU, então 'password_recovery' entra no CHECK.
            // Quando a blueprint consolidar o DER, este é o delta a registrar lá.
            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_event",
                table: "notifications",
                sql: """
                    event IN ('appointment_created', 'appointment_rescheduled',
                              'appointment_cancelled', 'appointment_reminder',
                              'credentialing_rejected', 'password_recovery')
                    """);

            // Central da plataforma e e-mail — sem SMS/push (DER §4.1, ADR-0009, HU-011).
            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_channel",
                table: "notifications",
                sql: "channel IN ('inbox', 'email')");

            // Fila de entrega do worker de e-mail (DER §4.1, ADR-0009).
            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_delivery_status",
                table: "notifications",
                sql: "delivery_status IN ('pending', 'sent', 'failed')");

            // Contador de tentativas nunca negativo (DER §4.1).
            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_attempts_non_negative",
                table: "notifications",
                sql: "delivery_attempts >= 0");

            // OMITIDOS de propósito até a HU-008 (a tabela appointments ainda não existe):
            //  · appointment_id + FK → appointments(id) RESTRICT (DER §4.1) — nula em
            //    credentialing_rejected/password_recovery; sem a tabela de destino não há FK.
            //  · ix_notifications_appointment (appointment_id) WHERE appointment_id IS NOT NULL.
            //  · ux_notifications_once_per_event UNIQUE (event, appointment_id, recipient_user_id,
            //    channel) WHERE appointment_id IS NOT NULL — idempotência do worker de lembrete.
            // Entram juntos numa migration futura, quando appointments existir (HU-008).
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Ordem inversa da criação: DROP TABLE remove no Postgres todos os índices (inclusive
            // parciais) e CHECKs nomeados dependentes — por isso não há DropIndex/DropConstraint
            // explícitos abaixo; a simetria Up→Down é completa por construção.
            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "password_reset_tokens");

            migrationBuilder.DropTable(
                name: "patients");

            migrationBuilder.DropTable(
                name: "refresh_tokens");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
