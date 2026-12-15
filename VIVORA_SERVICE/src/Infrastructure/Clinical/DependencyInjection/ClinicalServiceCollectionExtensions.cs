using Microsoft.Extensions.DependencyInjection;
using Vivora.Application.Clinical.Repositories;
using Vivora.Infrastructure.Clinical.Repositories;

namespace Vivora.Infrastructure.Clinical.DependencyInjection;

/// <summary>
/// Composição do módulo Clinical (HU-012/HU-014): o registro de atendimento, o pedido de
/// exames e a leitura do prontuário (DER §3.1–3.2). O adaptador do contrato consumidor vive na Infrastructure de
/// Scheduling, dona da consulta e do vínculo (ADR-0001/R2). Chamado pelo
/// AddVivoraInfrastructure.
/// </summary>
public static class ClinicalServiceCollectionExtensions
{
    public static IServiceCollection AddVivoraClinical(this IServiceCollection services)
    {
        services.AddScoped<IClinicalNoteRepository, ClinicalNoteRepository>();
        services.AddScoped<IExamRequestRepository, ExamRequestRepository>();
        return services;
    }
}
