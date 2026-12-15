using Microsoft.Extensions.DependencyInjection;
using Vivora.Application.Availability.Services;
using Vivora.Application.Clinical.Services;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Application.Scheduling.Services;
using Vivora.Infrastructure.Scheduling.Repositories;
using Vivora.Infrastructure.Scheduling.Services;

namespace Vivora.Infrastructure.Scheduling.DependencyInjection;

/// <summary>
/// Composição do módulo Scheduling (HU-008): a consulta confirmada e o vínculo de atendimento
/// (DER §2.4/§2.5), mais o adaptador do contrato consumidor de Availability — a leitura real das
/// consultas de pé que substitui o adaptador vazio da HU-007. Chamado pelo AddVivoraInfrastructure.
/// </summary>
public static class SchedulingServiceCollectionExtensions
{
    public static IServiceCollection AddVivoraScheduling(this IServiceCollection services)
    {
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();
        services.AddScoped<IProfessionalAppointmentsReader, ProfessionalAppointmentsReader>();
        services.AddScoped<IProfessionalAppointmentTimezoneReader, ProfessionalAppointmentTimezoneReader>();
        // HU-012: adaptador do contrato consumidor do Clinical — consulta e vínculo na medida
        // do registro de atendimento, sem expor a entidade de Scheduling.
        services.AddScoped<IAppointmentForClinicalNoteReader, AppointmentForClinicalNoteReader>();
        services.AddScoped<MontarNotificacoesDeConsulta>();
        return services;
    }
}
