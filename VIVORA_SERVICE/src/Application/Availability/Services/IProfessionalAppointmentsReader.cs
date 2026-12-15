namespace Vivora.Application.Availability.Services;

/// <summary>Período absoluto (UTC) de uma consulta de pé, como o Availability precisa dele.</summary>
/// <param name="StartsAt">Início absoluto da consulta.</param>
/// <param name="EndsAt">Fim absoluto da consulta.</param>
public sealed record BusyPeriod(DateTimeOffset StartsAt, DateTimeOffset EndsAt);

/// <summary>
/// Contrato consumidor de Availability (ADR-0001, par declarado Availability ↔ Scheduling):
/// as consultas de pé de um profissional num período — serve ao aviso "há consultas neste
/// período" (HU-007 AC3) e à subtração dos horários ocupados na leitura (ADR-0006 item 4).
/// A implementação é do dono dos dados (Scheduling, HU-008): lê as consultas de pé de
/// appointments. Intervalos semiabertos: tocar na borda não é sobrepor.
/// </summary>
public interface IProfessionalAppointmentsReader
{
    Task<IReadOnlyList<BusyPeriod>> ListOverlappingAsync(
        Guid professionalId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken);
}
