using Vivora.Application.Availability.Services;
using Vivora.Application.Identity.Repositories;
using Vivora.Domain.Kernel;

namespace Vivora.Infrastructure.Identity.Services;

/// <summary>
/// Adaptador do dono (Identity) do contrato consumidor de Availability (ADR-0001 R1/R2):
/// resolve o timezone IANA da âncora do profissional para a grade ser interpretada e o
/// relógio local dos bloqueios convertido (ADR-0006 item 6). Um nome de fuso gravado que o
/// runtime não conhece é estado que não deveria existir — invariante, não fluxo.
/// </summary>
internal sealed class ProfessionalTimezoneReader(
    IProfessionalRepository professionalRepository) : IProfessionalTimezoneReader
{
    public async Task<TimeZoneInfo?> GetTimezoneAsync(
        Guid professionalId, CancellationToken cancellationToken)
    {
        var professional = await professionalRepository.GetByIdAsync(professionalId, cancellationToken);
        if (professional is null)
            return null;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(professional.Timezone);
        }
        catch (TimeZoneNotFoundException)
        {
            throw new InvariantViolationException(
                $"O timezone '{professional.Timezone}' do profissional {professionalId} não é um fuso IANA conhecido.");
        }
        catch (InvalidTimeZoneException)
        {
            throw new InvariantViolationException(
                $"O timezone '{professional.Timezone}' do profissional {professionalId} não é um fuso IANA conhecido.");
        }
    }
}
