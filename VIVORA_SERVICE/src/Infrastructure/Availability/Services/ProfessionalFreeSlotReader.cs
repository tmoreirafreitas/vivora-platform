using Vivora.Application.Availability.Repositories;
using Vivora.Application.Availability.Services;
using Vivora.Application.Scheduling.Services;
using Vivora.Domain.Availability;
using Vivora.Domain.Kernel;

namespace Vivora.Infrastructure.Availability.Services;

/// <summary>
/// Adaptador do dono (Availability) do contrato consumidor de Scheduling (ADR-0001, par
/// Availability ↔ Scheduling): responde se um instante é exatamente um horário livre do
/// profissional, reusando a conta única de HU-007 — grade recortada pela duração vigente menos
/// exceções e consultas de pé, interpretada no fuso do profissional e limitada à janela visível
/// (futuro + horizonte configurado). A janela do cálculo é [início, início + duração): só o
/// slot que começa exatamente no instante pedido pode nascer nela.
/// </summary>
internal sealed class ProfessionalFreeSlotReader(
    IAvailabilitySettingsRepository settingsRepository,
    IWeeklyScheduleRepository weeklyScheduleRepository,
    IAvailabilityExceptionRepository exceptionRepository,
    IProfessionalTimezoneReader timezoneReader,
    IProfessionalAppointmentsReader appointmentsReader,
    TimeProvider timeProvider,
    int horizonDays) : IFreeSlotForProfessionalReader
{
    public async Task<FreeSlot?> GetFreeSlotAsync(
        Guid professionalId, DateTimeOffset startsAt, CancellationToken cancellationToken)
    {
        var settings = await settingsRepository.GetByProfessionalIdAsync(professionalId, cancellationToken);
        if (settings is null)
            return null;

        var inicioUtc = startsAt.ToUniversalTime();
        var fimUtc = inicioUtc.AddMinutes(settings.AppointmentDurationMinutes);
        var agora = timeProvider.GetUtcNow();
        if (inicioUtc < agora || fimUtc > agora.AddDays(horizonDays))
            return null;

        var timezone = await timezoneReader.GetTimezoneAsync(professionalId, cancellationToken)
            ?? throw new InvariantViolationException(
                $"O profissional {professionalId} não possui timezone (invariante do cadastro).");
        var grade = await weeklyScheduleRepository.ListByProfessionalIdAsync(professionalId, cancellationToken);
        var excecoes = await exceptionRepository.ListOverlappingAsync(
            professionalId, inicioUtc, fimUtc, cancellationToken);
        var consultas = await appointmentsReader.ListOverlappingAsync(
            professionalId, inicioUtc, fimUtc, cancellationToken);

        var slots = AvailableSlotsCalculator.Calculate(
            settings.AppointmentDurationMinutes,
            grade,
            excecoes,
            consultas.Select(consulta => (consulta.StartsAt, consulta.EndsAt)).ToList(),
            timezone,
            inicioUtc,
            fimUtc);
        var slot = slots.FirstOrDefault(s => s.StartsAt == inicioUtc);

        return slot is null
            ? null
            : new FreeSlot(slot.StartsAt, slot.EndsAt, settings.AppointmentDurationMinutes);
    }
}
