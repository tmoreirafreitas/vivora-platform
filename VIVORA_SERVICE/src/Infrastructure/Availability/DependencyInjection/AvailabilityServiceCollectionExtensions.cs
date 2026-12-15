using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vivora.Application.Availability.Repositories;
using Vivora.Application.Availability.Services;
using Vivora.Application.Scheduling.Services;
using Vivora.Infrastructure.Availability.Repositories;
using Vivora.Infrastructure.Availability.Services;

namespace Vivora.Infrastructure.Availability.DependencyInjection;

/// <summary>
/// Composição do módulo Availability (HU-007): grade, duração e exceções do profissional
/// (ADR-0006). Desde a HU-008 o contrato de consultas de Scheduling é servido pelo adaptador
/// real do módulo Scheduling; aqui nasce o adaptador do contrato consumidor inverso — o horário
/// livre exato que o agendamento confirma. O horizonte visível é parâmetro de configuração
/// (ADR-0006 item 7): abaixo de 1 a composição falha na hora. Chamado pelo AddVivoraInfrastructure.
/// </summary>
public static class AvailabilityServiceCollectionExtensions
{
    public static IServiceCollection AddVivoraAvailability(
        this IServiceCollection services, IConfiguration configuration)
    {
        var horizonteDias = configuration.GetValue("Disponibilidade:HorizonteDias", 60);
        if (horizonteDias < 1)
            throw new InvalidOperationException("Disponibilidade:HorizonteDias must be at least 1.");

        services.AddScoped<IAvailabilitySettingsRepository, AvailabilitySettingsRepository>();
        services.AddScoped<IWeeklyScheduleRepository, WeeklyScheduleRepository>();
        services.AddScoped<IAvailabilityExceptionRepository, AvailabilityExceptionRepository>();
        services.AddScoped<IFreeSlotForProfessionalReader>(sp => new ProfessionalFreeSlotReader(
            sp.GetRequiredService<IAvailabilitySettingsRepository>(),
            sp.GetRequiredService<IWeeklyScheduleRepository>(),
            sp.GetRequiredService<IAvailabilityExceptionRepository>(),
            sp.GetRequiredService<IProfessionalTimezoneReader>(),
            sp.GetRequiredService<IProfessionalAppointmentsReader>(),
            sp.GetRequiredService<TimeProvider>(),
            horizonteDias));
        return services;
    }
}
