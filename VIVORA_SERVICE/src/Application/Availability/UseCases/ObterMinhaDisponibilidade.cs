using Vivora.Application.Availability.Repositories;
using Vivora.Application.Availability.Responses;
using Vivora.Application.Availability.Services;
using Vivora.Domain.Availability;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Availability.UseCases;

/// <summary>
/// A disponibilidade editável do profissional autenticado (HU-007): duração vigente (ou a
/// ambiente de 30 minutos quando ele nunca configurou), o fuso da âncora em somente leitura
/// e a grade publicada. Os bloqueios pontuais têm listagem paginada própria
/// (<see cref="ListarMinhasExcecoes"/>) — coleção não mora embutida neste agregado
/// (Premissa V). O dono vem sempre do access JWT (a borda extrai o sub); vale em qualquer
/// situação do credenciamento — publicar é do perfil (R09), configurar a agenda é
/// preparação do dono.
/// </summary>
public sealed class ObterMinhaDisponibilidade(
    IAvailabilitySettingsRepository settingsRepository,
    IWeeklyScheduleRepository weeklyScheduleRepository,
    IProfessionalTimezoneReader timezoneReader)
{
    public async Task<Result<MinhaDisponibilidadeResumo>> ExecuteAsync(
        Guid professionalId, CancellationToken cancellationToken)
    {
        var timezone = await TimezoneExigido.ObterAsync(timezoneReader, professionalId, cancellationToken);
        var settings = await settingsRepository.GetByProfessionalIdAsync(professionalId, cancellationToken);
        var faixas = await weeklyScheduleRepository.ListByProfessionalIdAsync(professionalId, cancellationToken);

        return Result<MinhaDisponibilidadeResumo>.Ok(new MinhaDisponibilidadeResumo(
            settings?.AppointmentDurationMinutes ?? AvailabilitySettings.DefaultDurationMinutes,
            timezone.Id,
            faixas.Select(faixa => new FaixaResumo(faixa.Id, faixa.Weekday, faixa.StartTime, faixa.EndTime)).ToList()));
    }

    internal static ExcecaoResumo ParaResumo(AvailabilityException excecao) =>
        new(excecao.Id, excecao.ExceptionType, excecao.StartsAt, excecao.EndsAt, excecao.Reason);
}
