using Vivora.Application.Kernel;
using Vivora.Application.Scheduling.Errors;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Application.Scheduling.Responses;
using Vivora.Application.Scheduling.Services;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Scheduling.UseCases;

/// <summary>
/// Agenda futura do profissional (HU-009 AC1): as consultas a partir de agora — agendadas,
/// canceladas e já realizadas — em ordem crescente de início, paginadas na origem (Premissa V).
/// O nome de cada paciente é lido em lote pelo contrato consumidor — uma página, uma consulta
/// de nomes, nunca N+1. Passada não entra: o histórico completo é da HU-015.
/// </summary>
public sealed class ListarMinhaAgenda(
    IAppointmentRepository appointmentRepository,
    IPatientDisplayNamesReader patientNamesReader,
    TimeProvider timeProvider)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<AgendaConsultaResumo>>> ExecuteAsync(
        Guid professionalId, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<AgendaConsultaResumo>>.Fail(SchedulingErrors.PaginacaoInvalida);

        var consultas = await appointmentRepository.ListUpcomingByProfessionalAsync(
            professionalId, timeProvider.GetUtcNow(), pagina, tamanhoPagina, cancellationToken);

        var nomes = await patientNamesReader.GetDisplayNamesByIdsAsync(
            consultas.Select(consulta => consulta.PatientId).Distinct().ToList(),
            cancellationToken);

        var itens = consultas.Select(consulta => new AgendaConsultaResumo(
            consulta.Id,
            consulta.PatientId,
            nomes.GetValueOrDefault(consulta.PatientId, string.Empty),
            consulta.StartsAt,
            consulta.EndsAt,
            consulta.Status)).ToList();

        return Result<PagedList<AgendaConsultaResumo>>.Ok(
            new PagedList<AgendaConsultaResumo>(itens, consultas.TotalCount, pagina, tamanhoPagina));
    }
}
