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
/// Cancelar a própria consulta pela lista do paciente (HU-010 AC1/AC4): só consulta agendada
/// futura do próprio paciente. A consulta fica cancelada com o paciente como autor e instante
/// registrados — o mesmo comportamento da HU-009, pelo outro lado do vínculo — e o horário
/// volta a ficar livre (a <c>active_range</c> esvazia, ADR-0005). Consulta inexistente ou de
/// outro paciente devolve o mesmo 404, sem revelar existência; já encerrada ou no passado,
/// 409 tipado. A guarda de estado mora no domínio; aqui só se responde <c>Result</c> ao fluxo
/// previsível.
/// </summary>
public sealed class CancelarMinhaConsulta(
    IAppointmentRepository appointmentRepository,
    INotificationRepository notificacaoRepository,
    MontarNotificacoesDeConsulta montarNotificacoes,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<ConsultaEncerradaResumo>> ExecuteAsync(
        CancelarMinhaConsultaCommand command, CancellationToken cancellationToken)
    {
        var consulta = await appointmentRepository.GetByIdAndPatientIdTrackedAsync(
            command.AppointmentId, command.PatientId, cancellationToken);
        if (consulta is null)
            return Result<ConsultaEncerradaResumo>.Fail(SchedulingErrors.ConsultaNaoEncontrada);

        if (consulta.Status != AppointmentStatus.Scheduled)
            return Result<ConsultaEncerradaResumo>.Fail(SchedulingErrors.ConsultaJaEncerrada);

        var agora = timeProvider.GetUtcNow();
        if (consulta.StartsAt <= agora)
            return Result<ConsultaEncerradaResumo>.Fail(SchedulingErrors.ConsultaNoPassado);

        consulta.Cancel(command.PatientId, agora);

        // Aviso ao profissional e desconto do lembrete pendente na MESMA transação (HU-011 AC2/AC3).
        var aviso = await montarNotificacoes.ParaConsultaCanceladaAsync(
            consulta, command.PatientId, agora, cancellationToken);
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
