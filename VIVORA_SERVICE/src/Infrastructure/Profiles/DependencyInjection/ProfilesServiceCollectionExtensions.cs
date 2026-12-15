using Microsoft.Extensions.DependencyInjection;
using Vivora.Application.Availability.Services;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Scheduling.Services;
using Vivora.Infrastructure.Profiles.Repositories;
using Vivora.Infrastructure.Profiles.Services;

namespace Vivora.Infrastructure.Profiles.DependencyInjection;

/// <summary>
/// Composição do módulo Profiles (ADR-0001): credenciamento, vínculos de especialidade e
/// histórico de envios. A conta do profissional é provisionada pelo adaptador do Identity
/// (contrato consumidor IProfessionalAccountProvisioner, registrado no módulo dono).
/// Chamado pelo AddVivoraInfrastructure.
/// </summary>
public static class ProfilesServiceCollectionExtensions
{
    public static IServiceCollection AddVivoraProfiles(this IServiceCollection services)
    {
        services.AddScoped<ICredentialingRepository, CredentialingRepository>();
        services.AddScoped<ICredentialingReviewRepository, CredentialingReviewRepository>();
        services.AddScoped<IProfessionalLocationRepository, ProfessionalLocationRepository>();
        services.AddScoped<IProfessionalSpecialtyRepository, ProfessionalSpecialtyRepository>();
        services.AddScoped<ICredentialingSubmissionRepository, CredentialingSubmissionRepository>();
        services.AddScoped<IProfessionalSearchRepository, ProfessionalSearchRepository>();
        // HU-007: os horários livres públicos de Availability leem a publicação (R09) por
        // este contrato consumidor — a implementação é do dono dos dados (ADR-0001 R2).
        services.AddScoped<IProfessionalPublicationReader, ProfessionalPublicationReader>();
        // HU-008: o agendamento (Scheduling) lê a mesma publicação R09 pelo contrato consumidor
        // próprio — o adaptador delega ao leitor único acima, sem recalcular a política.
        services.AddScoped<IPublishedProfessionalReader, PublishedProfessionalReader>();
        return services;
    }
}
