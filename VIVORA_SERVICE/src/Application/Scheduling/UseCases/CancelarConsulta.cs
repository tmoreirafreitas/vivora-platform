using Vivora.Application.Kernel;
using Vivora.Application.Notifications.Repositories;
using Vivora.Application.Scheduling.Commands;
using Vivora.Application.Scheduling.Errors;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Application.Scheduling.Responses;
using Vivora.Application.Scheduling.Services;
using Vivora.Domain.Kernel;
using Vivora.Domain.Scheduling;

namespace Vivora.Application.Scheduling.UseCases;

/// <summary>
/// Cancelar uma consulta pela agenda do profissional (HU-009 AC2/AC5): só consulta agendada
/// futura do próprio profissional. A consulta fica cancelada com autor e instante registrados e
/// o horário volta a ficar livre — a linha sai da garantia de não-conflito no banco (a
/// <c>active_range</c> esvazia, ADR-0005). Consulta inexistente ou de outro profissional devolve
/// o mesmo 404, sem revelar existência; já encerrada ou no passado, 409 tipado. A guarda de
/// estado mora no domínio; aqui só se responde <c>Result</c> ao fluxo previsível.
/// </summary>
public sealed class CancelarConsulta(
    IAppointmentRepository appointmentRepository,
    INotificationRepository notificacaoRepository,
    MontarNotificacoesDeConsulta montarNotificacoes,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<ConsultaEncerradaResumo>> ExecuteAsync(
        CancelarConsultaCommand command, CancellationToken cancellationToken)
    {
        var consulta = await appointmentRepository.GetByIdAndProfessionalIdTrackedAsync(
            command.AppointmentId, command.ProfessionalId, cancellationToken);
        if (consulta is null)
            return Result<ConsultaEncerradaResumo>.Fail(SchedulingErrors.ConsultaNaoEncontrada);

        if (consulta.Status != AppointmentStatus.Scheduled)
            return Result<ConsultaEncerradaResumo>.Fail(SchedulingErrors.ConsultaJaEncerrada);

        var agora = timeProvider.GetUtcNow();
        if (consulta.StartsAt <= agora)
            return Result<ConsultaEncerradaResumo>.Fail(SchedulingErrors.ConsultaNaoCancelavel);

        consulta.Cancel(command.ProfessionalId, agora);

        // Aviso ao paciente e desconto do lembrete pendente na MESMA transação (HU-011 AC2/AC3).
        var aviso = await montarNotificacoes.ParaConsultaCanceladaAsync(
            consulta, command.ProfessionalId, agora, cancellationToken);
        foreach (var notificacao in aviso)
            await notificacaoRepository.AddAsync(notificacao, cancellationToken);

        var existentes = await notificacaoRepository.ListTrackedByAppointmentAsync(
            consulta.Id, cancellationToken);
        foreach (var lembrete in montarNotificacoes.LembretesParaDescartar(existentes, agora))
            notificacaoRepository.Remove(lembrete);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<ConsultaEncerradaResumo>.Fail([.. commit.Errors]);

        return Result<ConsultaEncerradaResumo>.Ok(new ConsultaEncerradaResumo(
            consulta.Id, consulta.PatientId, consulta.StartsAt, consulta.EndsAt, consulta.Status));
    }
}
