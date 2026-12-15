using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vivora.Domain.Identity;
using Vivora.Domain.Notifications;
using Vivora.Domain.Scheduling;

namespace Vivora.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento de notifications (DER §4.1 — HU-002/011). Os quatro CHECKs nomeados
/// (ck_notifications_event — incluindo password_recovery acrescentado pela HU-002 e os eventos
/// de consulta da HU-011 —, ck_notifications_channel, ck_notifications_delivery_status e
/// ck_notifications_attempts_non_negative) entram na migration como SQL explícito: o EF Core
/// não expõe CHECK com nome via Fluent, e os nomes do DER são contrato verificado pelos
/// testes de integração. Desde a HU-011 a linha carrega a consulta de origem
/// (appointment_id + FK + índices parcial e único por evento-consulta-destinatário-canal).
/// </summary>
internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(n => n.RecipientUserId)
            .HasColumnName("recipient_user_id")
            .IsRequired();

        builder.Property(n => n.Event)
            .HasColumnName("event")
            .IsRequired();

        builder.Property(n => n.Channel)
            .HasColumnName("channel")
            .IsRequired();

        builder.Property(n => n.Title)
            .HasColumnName("title")
            .IsRequired();

        builder.Property(n => n.Body)
            .HasColumnName("body");

        builder.Property(n => n.Payload)
            .HasColumnName("payload")
            .HasMaxLength(256); // capacidade de link opaca (43 chars) — limite defensivo, nullable

        builder.Property(n => n.AppointmentId)
            .HasColumnName("appointment_id");

        builder.Property(n => n.ScheduledFor)
            .HasColumnName("scheduled_for")
            .HasDefaultValueSql("now()");

        builder.Property(n => n.ReadAt)
            .HasColumnName("read_at");

        builder.Property(n => n.DeliveryStatus)
            .HasColumnName("delivery_status")
            .IsRequired()
            .HasDefaultValue("pending"); // DER §4.1: o estado nasce pendente; inbox é escrito 'sent' pela aplicação.

        builder.Property(n => n.DeliveryAttempts)
            .HasColumnName("delivery_attempts")
            .IsRequired()
            .HasDefaultValue(0); // DER §4.1: contador zerado na criação.

        builder.Property(n => n.NextAttemptAt)
            .HasColumnName("next_attempt_at");

        builder.Property(n => n.LastError)
            .HasColumnName("last_error");

        builder.Property(n => n.SentAt)
            .HasColumnName("sent_at");

        builder.Property(n => n.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(n => n.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        // Central em ordem cronológica com paginação (HU-011 AC4, Premissa V).
        builder.HasIndex(n => new { n.RecipientUserId, n.CreatedAt })
            .HasDatabaseName("ix_notifications_recipient_created")
            .IsDescending(false, true);

        // Worker de e-mail (ADR-0009): o que vence e o que precisa de retentativa,
        // sem varrer a tabela inteira.
        builder.HasIndex(n => new { n.ScheduledFor, n.NextAttemptAt })
            .HasDatabaseName("ix_notifications_pending")
            .HasFilter("delivery_status IN ('pending', 'failed')");

        // Contador de não lidas da central: índice parcial pequeno e específico.
        builder.HasIndex(n => n.RecipientUserId)
            .HasDatabaseName("ix_notifications_unread")
            .HasFilter("channel = 'inbox' AND read_at IS NULL");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(n => n.RecipientUserId)
            .HasConstraintName("fk_notifications_users")
            .OnDelete(DeleteBehavior.Restrict);

        // Origem dos eventos de agendamento (HU-011, DER §4.1): a FK sustenta a consulta sem
        // apagar comunicações quando ela for encerrada (RESTRICT, como o destinatário).
        builder.HasOne<Appointment>()
            .WithMany()
            .HasForeignKey(n => n.AppointmentId)
            .HasConstraintName("fk_notifications_appointments")
            .OnDelete(DeleteBehavior.Restrict);

        // Leitura do worker/central por consulta e idempotência do lembrete (DER §4.1).
        builder.HasIndex(n => n.AppointmentId)
            .HasDatabaseName("ix_notifications_appointment")
            .HasFilter("appointment_id IS NOT NULL");

        builder.HasIndex(n => new { n.Event, n.AppointmentId, n.RecipientUserId, n.Channel })
            .HasDatabaseName("ux_notifications_once_per_event")
            .IsUnique()
            .HasFilter("appointment_id IS NOT NULL");
    }
}
