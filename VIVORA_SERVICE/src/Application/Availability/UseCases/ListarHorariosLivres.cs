using Vivora.Application.Availability.Errors;
using Vivora.Application.Availability.Repositories;
using Vivora.Application.Availability.Responses;
using Vivora.Application.Availability.Services;
using Vivora.Application.Kernel;
using Vivora.Domain.Availability;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Availability.UseCases;

/// <summary>
/// Horários livres públicos de um profissional publicado (HU-007 AC1/AC2/AC5): grade
/// expandida pela duração, menos exceções, menos consultas de pé — calculado na leitura
/// sobre a janela pedida, limitada ao horizonte visível (ADR-0006 itens 4 e 7). Só existe
/// para publicado (política R09 via contrato): o resto é o mesmo 404 do inexistente. A
/// página é limitada (Premissa V); página vazia é resultado válido, nunca erro. O cálculo
/// trabalha sobre o conjunto limitado pela janela — a grade de um profissional é dezena de
/// linhas, a janela é parâmetro, nunca um volume sem limite.
/// </summary>
public sealed class ListarHorariosLivres(
    IProfessionalPublicationReader publicationReader,
    IProfessionalTimezoneReader timezoneReader,
    IAvailabilitySettingsRepository settingsRepository,
    IWeeklyScheduleRepository weeklyScheduleRepository,
    IAvailabilityExceptionRepository exceptionRepository,
    IProfessionalAppointmentsReader appointmentsReader,
    TimeProvider timeProvider,
    int horizonDays)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<HorarioLivreResumo>>> ExecuteAsync(
        Guid professionalId,
        DateTimeOffset? inicio,
        DateTimeOffset? fim,
        int pagina,
        int tamanhoPagina,
        CancellationToken cancellationToken)
    {
        if (!await publicationReader.IsPublishedAsync(professionalId, cancellationToken))
            return Result<PagedList<HorarioLivreResumo>>.Fail(AvailabilityErrors.PerfilNaoEncontrado);

        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<HorarioLivreResumo>>.Fail(AvailabilityErrors.PaginacaoInvalida);

        if (inicio.HasValue && fim.HasValue && fim.Value <= inicio.Value)
            return Result<PagedList<HorarioLivreResumo>>.Fail(AvailabilityErrors.PeriodoInvalido);

        var (windowStart, windowEnd) = ResolveWindow(inicio, fim);
        if (windowEnd <= windowStart)
            return Result<PagedList<HorarioLivreResumo>>.Ok(
                new PagedList<HorarioLivreResumo>([], 0, pagina, tamanhoPagina));

        var settings = await settingsRepository.GetByProfessionalIdAsync(professionalId, cancellationToken);
        if (settings is null)
            return Result<PagedList<HorarioLivreResumo>>.Ok(
                new PagedList<HorarioLivreResumo>([], 0, pagina, tamanhoPagina));

        var slots = await CalculateFreeSlotsAsync(
            professionalId, settings, windowStart, windowEnd, cancellationToken);
        return Result<PagedList<HorarioLivreResumo>>.Ok(Paginate(slots, pagina, tamanhoPagina));
    }

    /// <summary>Janela pedida limitada ao horizonte: nunca antes de agora, nunca além de agora + horizonte configurado.</summary>
    private (DateTimeOffset Start, DateTimeOffset End) ResolveWindow(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        var agora = timeProvider.GetUtcNow();
        var horizonteFim = agora.AddDays(horizonDays);
        // Normaliza para UTC: parâmetros de consulta ao banco exigem offset zero.
        var start = inicio is not null && inicio.Value > agora ? inicio.Value.ToUniversalTime() : agora;
        var end = fim is null || fim.Value > horizonteFim ? horizonteFim : fim.Value.ToUniversalTime();
        return (start, end);
    }

    private async Task<IReadOnlyList<AvailableSlot>> CalculateFreeSlotsAsync(
        Guid professionalId,
        AvailabilitySettings settings,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        CancellationToken cancellationToken)
    {
        var timezone = await TimezoneExigido.ObterAsync(
            timezoneReader, professionalId, cancellationToken);
        var grade = await weeklyScheduleRepository.ListByProfessionalIdAsync(professionalId, cancellationToken);
        var excecoes = await exceptionRepository.ListOverlappingAsync(
            professionalId, windowStart, windowEnd, cancellationToken);
        var consultas = await appointmentsReader.ListOverlappingAsync(
            professionalId, windowStart, windowEnd, cancellationToken);

        return AvailableSlotsCalculator.Calculate(
            settings.AppointmentDurationMinutes,
            grade,
            excecoes,
            consultas.Select(consulta => (consulta.StartsAt, consulta.EndsAt)).ToList(),
            timezone,
            windowStart,
            windowEnd);
    }

    /// <summary>Pagina sobre o cálculo já limitado pela janela; o Skip usa long para página extrema não transbordar.</summary>
    private static PagedList<HorarioLivreResumo> Paginate(
        IReadOnlyList<AvailableSlot> slots, int pagina, int tamanhoPagina)
    {
        var skip = (long)(pagina - 1) * tamanhoPagina;
        var itens = skip >= slots.Count
            ? []
            : slots.Skip((int)skip).Take(tamanhoPagina)
                .Select(slot => new HorarioLivreResumo(slot.StartsAt, slot.EndsAt))
                .ToList();
        return new PagedList<HorarioLivreResumo>(itens, slots.Count, pagina, tamanhoPagina);
    }
}
