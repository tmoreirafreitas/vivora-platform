using Vivora.Application.Clinical.Errors;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Clinical.Services;
using Vivora.Application.Kernel;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.UseCases;

/// <summary>
/// Consultas realizadas deste profissional com este paciente ainda sem registro (HU-012):
/// a agenda só lista futuras, então é na tela do prontuário que a realizada passada sem
/// registro se alcança para ser escrita. Só com vínculo — sem vínculo, o mesmo 404 do
/// prontuário, sem confirmar existência (R04). Página decrescente por início, paginada na
/// origem (Premissa V).
/// </summary>
public sealed class ListarConsultasRealizadasSemRegistro(
    IAppointmentForClinicalNoteReader appointmentReader,
    IClinicalNoteRepository noteRepository)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<ConsultaRealizadaResumo>>> ExecuteAsync(
        Guid professionalId, Guid patientId, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<ConsultaRealizadaResumo>>.Fail(ClinicalErrors.PaginacaoInvalida);

        if (!await appointmentReader.HasCareLinkAsync(patientId, professionalId, cancellationToken))
            return Result<PagedList<ConsultaRealizadaResumo>>.Fail(ClinicalErrors.ProntuarioNaoEncontrado);

        var paginaConsultas = await noteRepository.ListCompletedWithoutNotePageAsync(
            professionalId, patientId, pagina, tamanhoPagina, cancellationToken);

        var itens = paginaConsultas.Select(linha => new ConsultaRealizadaResumo(
            linha.AppointmentId, linha.StartsAt, linha.EndsAt)).ToList();

        return Result<PagedList<ConsultaRealizadaResumo>>.Ok(
            new PagedList<ConsultaRealizadaResumo>(itens, paginaConsultas.TotalCount, pagina, tamanhoPagina));
    }
}
