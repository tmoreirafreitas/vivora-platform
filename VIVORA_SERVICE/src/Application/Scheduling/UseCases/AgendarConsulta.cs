using Vivora.Application.Scheduling.Commands;
using Vivora.Application.Scheduling.Errors;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Application.Scheduling.Responses;
using Vivora.Application.Scheduling.Services;
using Vivora.Domain.Kernel;
using Vivora.Domain.Scheduling;

namespace Vivora.Application.Scheduling.UseCases;

/// <summary>
/// Agendar uma consulta com confirmação imediata (HU-008 AC1): o paciente escolhe um horário
/// livre de profissional publicado e o sistema o confirma no ato, sem aprovação prévia. A ordem
/// das recusas é a do barramento: não publicado (404 único, sem revelar), horário que não está
/// livre (409 — ocupado, bloqueado, fora da grade recortada ou da janela visível) e sobreposição
/// da própria agenda (409). A disputa simultânea que passa pelas duas checagens é decidida no
/// banco pelas EXCLUDE (ADR-0005) — o repositório converte a violação no mesmo erro tipado. O
/// vínculo com o profissional nasce na mesma transação da consulta (AC6).
/// </summary>
public sealed class AgendarConsulta(
    IPublishedProfessionalReader publicationReader,
    IFreeSlotForProfessionalReader freeSlotReader,
    IAppointmentRepository appointmentRepository,
    MontarNotificacoesDeConsulta montarNotificacoes,
    TimeProvider timeProvider)
{
    public async Task<Result<ConsultaConfirmadaResumo>> ExecuteAsync(
        AgendarConsultaCommand command, CancellationToken cancellationToken)
    {
        if (!await publicationReader.IsPublishedAsync(command.ProfessionalId, cancellationToken))
            return Result<ConsultaConfirmadaResumo>.Fail(SchedulingErrors.PerfilNaoEncontrado);

        var inicioUtc = command.StartsAt.ToUniversalTime();
        var slot = await freeSlotReader.GetFreeSlotAsync(
            command.ProfessionalId, inicioUtc, cancellationToken);
        if (slot is null)
            return Result<ConsultaConfirmadaResumo>.Fail(SchedulingErrors.HorarioIndisponivel);

        var sobrepostas = await appointmentRepository.ListOverlappingByPatientAsync(
            command.PatientId, slot.StartsAt, slot.EndsAt, cancellationToken);
        if (sobrepostas.Count > 0)
            return Result<ConsultaConfirmadaResumo>.Fail(SchedulingErrors.ConflitoNaSuaAgenda);

        var agora = timeProvider.GetUtcNow();
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), command.PatientId, command.ProfessionalId,
            slot.StartsAt, slot.EndsAt, slot.DurationMinutes, agora);
        var vinculo = CareLink.Create(
            Guid.CreateVersion7(), command.PatientId, command.ProfessionalId, agora);

        // Confirmação e lembrete nascem na mesma transação da consulta (HU-011, ADR-0009 item 1).
        var notificacoes = await montarNotificacoes.ParaConsultaConfirmadaAsync(
            consulta, agora, cancellationToken);

        var salva = await appointmentRepository.SaveNewBookingAsync(
            consulta, vinculo, notificacoes, cancellationToken);
        if (salva.IsFailure)
            return Result<ConsultaConfirmadaResumo>.Fail([.. salva.Errors]);

        return Result<ConsultaConfirmadaResumo>.Ok(new ConsultaConfirmadaResumo(
            consulta.Id, consulta.ProfessionalId, consulta.StartsAt, consulta.EndsAt, consulta.Status));
    }
}
