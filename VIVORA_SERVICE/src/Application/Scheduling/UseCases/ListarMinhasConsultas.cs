using Vivora.Application.Scheduling.Errors;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Application.Scheduling.Responses;
using Vivora.Application.Scheduling.Services;
using Vivora.Application.Kernel;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Scheduling.UseCases;

/// <summary>
/// Próximas consultas do paciente (HU-008 AC5 + HU-009 AC3): as agendadas e as já canceladas
/// que ainda vão acontecer, em ordem crescente de início, paginadas na origem (Premissa V). O
/// nome de cada profissional é lido em lote pelo contrato consumidor — uma página, uma consulta
/// de nomes, nunca N+1. Realizadas e passadas não são "próximas": o histórico completo é HU-015.
/// </summary>
public sealed class ListarMinhasConsultas(
    IAppointmentRepository appointmentRepository,
    IProfessionalDisplayNamesReader displayNamesReader,
    TimeProvider timeProvider)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<MinhaConsultaResumo>>> ExecuteAsync(
        Guid patientId, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<MinhaConsultaResumo>>.Fail(SchedulingErrors.PaginacaoInvalida);

        var consultas = await appointmentRepository.ListUpcomingByPatientAsync(
            patientId, timeProvider.GetUtcNow(), pagina, tamanhoPagina, cancellationToken);

        return Result<PagedList<MinhaConsultaResumo>>.Ok(
            await ConsultasDoPacienteResumidas.MontarAsync(consultas, displayNamesReader, cancellationToken));
    }
}
