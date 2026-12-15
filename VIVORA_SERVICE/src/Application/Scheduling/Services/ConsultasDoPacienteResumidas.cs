using Vivora.Application.Kernel;
using Vivora.Application.Scheduling.Responses;
using Vivora.Domain.Scheduling;

namespace Vivora.Application.Scheduling.Services;

/// <summary>
/// Página de consultas do paciente como a lista dele consome (próximas — HU-008/009 — e
/// histórico — HU-015): o nome de cada profissional lido em lote pelo contrato consumidor,
/// uma consulta de nomes por página, nunca N+1.
/// </summary>
public static class ConsultasDoPacienteResumidas
{
    public static async Task<PagedList<MinhaConsultaResumo>> MontarAsync(
        PagedList<Appointment> consultas,
        IProfessionalDisplayNamesReader displayNamesReader,
        CancellationToken cancellationToken)
    {
        var nomes = await displayNamesReader.GetDisplayNamesByIdsAsync(
            consultas.Select(consulta => consulta.ProfessionalId).Distinct().ToList(),
            cancellationToken);

        var itens = consultas.Select(consulta => new MinhaConsultaResumo(
            consulta.Id,
            consulta.ProfessionalId,
            nomes.GetValueOrDefault(consulta.ProfessionalId, string.Empty),
            consulta.StartsAt,
            consulta.EndsAt,
            consulta.Status)).ToList();

        return new PagedList<MinhaConsultaResumo>(itens, consultas.TotalCount, consultas.PageNumber, consultas.PageSize);
    }
}
