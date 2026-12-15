using Vivora.Application.Kernel;
using Vivora.Application.Scheduling.Errors;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Application.Scheduling.Responses;
using Vivora.Application.Scheduling.Services;
using Vivora.Domain.Kernel;
using Vivora.Domain.Scheduling;

namespace Vivora.Application.Scheduling.UseCases;

/// <summary>
/// Histórico de consultas do paciente (HU-015 AC1): todas as consultas do titular —
/// agendadas, realizadas e canceladas, passadas e futuras —, da mais recente à mais antiga,
/// com filtro opcional por situação, paginadas na origem (Premissa V). O titular é sempre o
/// sub do JWT; o nome de cada profissional é lido em lote pelo contrato consumidor — uma
/// página, uma consulta de nomes, nunca N+1.
/// </summary>
public sealed class ListarMeuHistorico(
    IAppointmentRepository appointmentRepository,
    IProfessionalDisplayNamesReader displayNamesReader)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<MinhaConsultaResumo>>> ExecuteAsync(
        Guid patientId, string? situacao, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<MinhaConsultaResumo>>.Fail(SchedulingErrors.PaginacaoInvalida);

        if (situacao is not null && !AppointmentStatus.IsValid(situacao))
            return Result<PagedList<MinhaConsultaResumo>>.Fail(SchedulingErrors.SituacaoInvalida);

        var consultas = await appointmentRepository.ListHistoryByPatientAsync(
            patientId, situacao, pagina, tamanhoPagina, cancellationToken);

        return Result<PagedList<MinhaConsultaResumo>>.Ok(
            await ConsultasDoPacienteResumidas.MontarAsync(consultas, displayNamesReader, cancellationToken));
    }
}
