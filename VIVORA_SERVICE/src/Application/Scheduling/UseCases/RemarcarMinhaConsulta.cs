using Vivora.Application.Notifications.Repositories;
using Vivora.Application.Scheduling.Commands;
using Vivora.Application.Scheduling.Errors;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Application.Scheduling.Responses;
using Vivora.Application.Scheduling.Services;
using Vivora.Domain.Kernel;
using Vivora.Domain.Notifications;
using Vivora.Domain.Scheduling;

namespace Vivora.Application.Scheduling.UseCases;

/// <summary>
/// Remarcar a própria consulta para outro horário livre do mesmo profissional, num único fluxo
/// (HU-010 AC2/AC3/AC4): a mesma consulta troca de intervalo na mesma transação — o horário
/// antigo é liberado e o novo garantido juntos, então a consulta nunca fica sem horário. A
/// ordem das recusas é a do barramento: dono/estado/prazo (404 único, 409 encerrada, 409 no
/// passado), horário que não está livre no profissional (409 — incluída a disputa que ocupa o
/// alvo durante o fluxo) e sobreposição da própria agenda com outra consulta (409). A disputa
/// simultânea que passa pelas checagens é decidida no banco pelas EXCLUDE (ADR-0005) — o
/// repositório converte a violação no mesmo erro tipado e a atualização desfaz inteira: a
/// consulta original permanece intacta no horário antigo. Não se checa publicação: o vínculo já
/// existe e o novo horário só nasce da grade vigente, lida pelo contrato de disponibilidade.
/// </summary>
public sealed class RemarcarMinhaConsulta(
    IFreeSlotForProfessionalReader freeSlotReader,
    IAppointmentRepository appointmentRepository,
    INotificationRepository notificacaoRepository,
    MontarNotificacoesDeConsulta montarNotificacoes,
    TimeProvider timeProvider)
{
    public async Task<Result<ConsultaConfirmadaResumo>> ExecuteAsync(
        RemarcarMinhaConsultaCommand command, CancellationToken cancellationToken)
    {
        var consulta = await appointmentRepository.GetByIdAndPatientIdTrackedAsync(
            command.AppointmentId, command.PatientId, cancellationToken);
        if (consulta is null)
            return Result<ConsultaConfirmadaResumo>.Fail(SchedulingErrors.ConsultaNaoEncontrada);

        if (consulta.Status != AppointmentStatus.Scheduled)
            return Result<ConsultaConfirmadaResumo>.Fail(SchedulingErrors.ConsultaJaEncerrada);

        var agora = timeProvider.GetUtcNow();
        if (consulta.StartsAt <= agora)
            return Result<ConsultaConfirmadaResumo>.Fail(SchedulingErrors.ConsultaNoPassado);

        var slot = await freeSlotReader.GetFreeSlotAsync(
            consulta.ProfessionalId, command.StartsAt.ToUniversalTime(), cancellationToken);
        if (slot is null)
            return Result<ConsultaConfirmadaResumo>.Fail(SchedulingErrors.HorarioIndisponivel);

        var sobrepostas = await appointmentRepository.ListOverlappingByPatientAsync(
            command.PatientId, slot.StartsAt, slot.EndsAt, cancellationToken);
        if (sobrepostas.Any(outra => outra.Id != consulta.Id))
            return Result<ConsultaConfirmadaResumo>.Fail(SchedulingErrors.ConflitoNaSuaAgenda);

        consulta.Reschedule(slot.StartsAt, slot.EndsAt, slot.DurationMinutes, agora);

        // Lembrete re-marcado e aviso aos dois lados na MESMA transação (HU-011): as linhas
        // existentes são rastreadas e atualizadas no ato; só as que faltarem são inseridas.
        var existentes = await notificacaoRepository.ListTrackedByAppointmentAsync(
            consulta.Id, cancellationToken);
        var novas = new List<Notification>();
        novas.AddRange(await montarNotificacoes.SincronizarLembretesAsync(
            existentes.Where(n => n.Event == Notification.Events.AppointmentReminder).ToList(),
            consulta, agora, cancellationToken));
        novas.AddRange(await montarNotificacoes.SincronizarAvisoRemarcacaoAsync(
            existentes.Where(n => n.Event == Notification.Events.AppointmentRescheduled).ToList(),
            consulta, agora, cancellationToken));

        var salva = await appointmentRepository.SaveRescheduledBookingAsync(consulta, novas, cancellationToken);
        if (salva.IsFailure)
            return Result<ConsultaConfirmadaResumo>.Fail([.. salva.Errors]);

        return Result<ConsultaConfirmadaResumo>.Ok(new ConsultaConfirmadaResumo(
            consulta.Id, consulta.ProfessionalId, consulta.StartsAt, consulta.EndsAt, consulta.Status));
    }
}
