using Vivora.Application.Clinical.Errors;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Kernel;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.UseCases;

/// <summary>
/// Lista "Meus pacientes" do profissional (HU-013 AC4): apenas os pacientes com vínculo de
/// atendimento — o profissional só encontra quem atende, nunca busca na base inteira. O
/// vínculo sobrevive ao cancelamento (AC2), então quem já foi agendado continua na lista.
/// Paginada na origem (Premissa V); o filtro por nome é opcional e aparado.
/// </summary>
public sealed class ListarMeusPacientes(IClinicalNoteRepository noteRepository)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    /// <summary>Teto do filtro por nome: entrada externa nunca chega sem limite à consulta.</summary>
    public const int MaxNameFilterLength = 100;

    public async Task<Result<PagedList<PacienteVinculadoResumo>>> ExecuteAsync(
        Guid professionalId, string? nome, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<PacienteVinculadoResumo>>.Fail(ClinicalErrors.PaginacaoInvalida);

        var filtro = string.IsNullOrWhiteSpace(nome) ? null : nome.Trim();
        if (filtro?.Length > MaxNameFilterLength)
            return Result<PagedList<PacienteVinculadoResumo>>.Fail(ClinicalErrors.FiltroNomeInvalido);

        var paginaPacientes = await noteRepository.ListLinkedPatientsPageAsync(
            professionalId, filtro, pagina, tamanhoPagina, cancellationToken);

        return Result<PagedList<PacienteVinculadoResumo>>.Ok(paginaPacientes);
    }
}
