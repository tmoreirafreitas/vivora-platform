using Vivora.Application.Availability.Commands;
using Vivora.Application.Availability.Errors;
using Vivora.Application.Availability.Repositories;
using Vivora.Application.Availability.Responses;
using Vivora.Application.Kernel;
using Vivora.Domain.Availability;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Availability.UseCases;

/// <summary>
/// Publicar ou editar a própria grade semanal com a duração (HU-007 AC1/AC5): substitui o
/// conjunto de faixas e a duração numa transação só — editar vale para os horários ainda
/// livres e nunca toca consultas já marcadas (ADR-0006 item 5). Regras do conjunto devolvem
/// Result (ADR-0006 item 8): faixas do mesmo dia não se sobrepõem e a duração precisa caber
/// na menor faixa; a forma de cada faixa é invariante da entidade.
/// </summary>
public sealed class SalvarMinhaGrade(
    IAvailabilitySettingsRepository settingsRepository,
    IWeeklyScheduleRepository weeklyScheduleRepository,
    ObterMinhaDisponibilidade obterMinhaDisponibilidade,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<MinhaDisponibilidadeResumo>> ExecuteAsync(
        SalvarMinhaGradeCommand command, CancellationToken cancellationToken)
    {
        if (HasOverlappingRanges(command.Faixas))
            return Result<MinhaDisponibilidadeResumo>.Fail(AvailabilityErrors.FaixaSobreposta);

        if (command.Faixas.Count > 0 &&
            command.DuracaoMinutos > command.Faixas.Min(faixa => (faixa.Fim - faixa.Inicio).TotalMinutes))
            return Result<MinhaDisponibilidadeResumo>.Fail(AvailabilityErrors.DuracaoMaiorQueMenorFaixa);

        var agora = timeProvider.GetUtcNow();
        var settings = await settingsRepository.GetByProfessionalIdAsync(
            command.ProfessionalId, cancellationToken);
        if (settings is null)
        {
            await settingsRepository.AddAsync(
                AvailabilitySettings.Create(command.ProfessionalId, command.DuracaoMinutos, agora),
                cancellationToken);
        }
        else
        {
            settings.ChangeDuration(command.DuracaoMinutos, agora);
        }

        var faixasAtuais = await weeklyScheduleRepository.ListByProfessionalIdAsync(
            command.ProfessionalId, cancellationToken);
        var faixasNovas = command.Faixas
            .Select(faixa => WeeklySchedule.Create(
                Guid.CreateVersion7(), command.ProfessionalId, faixa.DiaSemana, faixa.Inicio, faixa.Fim, agora))
            .ToList();

        weeklyScheduleRepository.RemoveRange(faixasAtuais);
        await weeklyScheduleRepository.AddRangeAsync(faixasNovas, cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<MinhaDisponibilidadeResumo>.Fail([.. commit.Errors]);

        return await obterMinhaDisponibilidade.ExecuteAsync(command.ProfessionalId, cancellationToken);
    }
    /// <summary>Faixas ordenadas por dia e relógio: sobreposição é vizinho que começa antes do fim do anterior.</summary>
    private static bool HasOverlappingRanges(IReadOnlyList<FaixaGradeCommand> faixas)
    {
        FaixaGradeCommand? anterior = null;
        foreach (var faixa in faixas.OrderBy(f => f.DiaSemana).ThenBy(f => f.Inicio))
        {
            if (anterior is not null && anterior.DiaSemana == faixa.DiaSemana && faixa.Inicio < anterior.Fim)
                return true;
            anterior = faixa;
        }

        return false;
    }
}
