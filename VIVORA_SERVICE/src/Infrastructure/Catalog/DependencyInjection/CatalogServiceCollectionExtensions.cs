using Microsoft.Extensions.DependencyInjection;
using Vivora.Application.Catalog.Repositories;
using Vivora.Infrastructure.Catalog.Repositories;

namespace Vivora.Infrastructure.Catalog.DependencyInjection;

/// <summary>
/// Composição do módulo Catalog (ADR-0001): somente leitura do catálogo fixo — nenhum
/// adaptador de escrita existe, porque profissional nenhum cria especialidade. Chamado pelo
/// AddVivoraInfrastructure.
/// </summary>
public static class CatalogServiceCollectionExtensions
{
    public static IServiceCollection AddVivoraCatalog(this IServiceCollection services)
    {
        services.AddScoped<ISpecialtyRepository, SpecialtyRepository>();
        return services;
    }
}
