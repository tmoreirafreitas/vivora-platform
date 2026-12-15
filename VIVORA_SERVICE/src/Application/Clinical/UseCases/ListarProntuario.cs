using Vivora.Application.Clinical.Errors;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Clinical.Services;
using Vivora.Application.Kernel;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.UseCases;

/// <summary>
/// Prontuário único do paciente para o profissional (HU-012 AC5): só com vínculo de
/// atendimento vigente — sem vínculo (ou paciente inexistente), o mesmo 404 tipado, sem
/// confirmar existência (R04). Com vínculo, a página cronológica crescente de registros e
/// pedidos de exames de todos os autores (HU-014 AC2/AC4), cada item identificado pelo autor
/// e pela data, paginada na origem (Premissa V). O vínculo sobrevive ao cancelamento (R03) — é a tabela de
/// Scheduling quem responde, por contrato.
/// </summary>
public sealed class ListarProntuario(
    IAppointmentForClinicalNoteReader appointmentReader,
    IClinicalNoteRepository noteRepository)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<ProntuarioResumo>> ExecuteAsync(
        Guid professionalId, Guid patientId, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<ProntuarioResumo>.Fail(ClinicalErrors.PaginacaoInvalida);

        if (!await appointmentReader.HasCareLinkAsync(patientId, professionalId, cancellationToken))
            return Result<ProntuarioResumo>.Fail(ClinicalErrors.ProntuarioNaoEncontrado);

        var nomePaciente = await noteRepository.GetPatientNameAsync(patientId, cancellationToken);
        var paginaItens = await noteRepository.ListByPatientPageAsync(
            new ProntuarioRecorte(patientId, AppointmentId: null, MaisRecentesPrimeiro: false),
            pagina, tamanhoPagina, cancellationToken);

        return Result<ProntuarioResumo>.Ok(ProntuarioResumo.From(patientId, nomePaciente, paginaItens));
    }
}
