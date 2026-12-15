using Vivora.Application.Clinical.Errors;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Clinical.Services;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.UseCases;

/// <summary>
/// Prontuário do próprio paciente (HU-015 AC2/AC4, LGPD — acesso do titular aos próprios
/// dados): tudo o que foi registrado sobre ele — registros de atendimento e pedidos de exames
/// de todos os autores —, do mais recente ao mais antigo, com autor e data, paginado na origem
/// (Premissa V). O titular é sempre o sub do JWT, então ninguém lê o prontuário alheio por
/// aqui. Com a consulta informada, só os itens daquele atendimento: consulta inexistente ou de
/// outro paciente devolvem o mesmo 404, sem confirmar existência (R04).
/// </summary>
public sealed class ListarMeuProntuario(
    IAppointmentForClinicalNoteReader appointmentReader,
    IClinicalNoteRepository noteRepository)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<ProntuarioResumo>> ExecuteAsync(
        Guid patientId, Guid? appointmentId, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<ProntuarioResumo>.Fail(ClinicalErrors.PaginacaoInvalida);

        if (appointmentId is { } consultaId && !await PertenceAoTitularAsync(consultaId, patientId, cancellationToken))
            return Result<ProntuarioResumo>.Fail(ClinicalErrors.ConsultaNaoEncontrada);

        var nomePaciente = await noteRepository.GetPatientNameAsync(patientId, cancellationToken);
        var paginaItens = await noteRepository.ListByPatientPageAsync(
            new ProntuarioRecorte(patientId, appointmentId, MaisRecentesPrimeiro: true),
            pagina, tamanhoPagina, cancellationToken);

        return Result<ProntuarioResumo>.Ok(ProntuarioResumo.From(patientId, nomePaciente, paginaItens));
    }

    private async Task<bool> PertenceAoTitularAsync(Guid appointmentId, Guid patientId, CancellationToken cancellationToken)
    {
        var consulta = await appointmentReader.GetByIdAsync(appointmentId, cancellationToken);
        return consulta is not null && consulta.PatientId == patientId;
    }
}
