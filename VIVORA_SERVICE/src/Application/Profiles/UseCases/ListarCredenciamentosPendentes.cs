using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Application.Profiles.Errors;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// Fila de validação do administrador (HU-005 AC1): cadastros pendentes com os dados
/// declarados, do envio mais antigo ao mais recente, paginados (Premissa V: página ≥ 1,
/// tamanho 1..100, padrão 10). A autorização de papel admin acontece na borda (política da
/// rota); aqui só se decide a faixa válida e se traduz a leitura para a resposta.
/// </summary>
public sealed class ListarCredenciamentosPendentes(ICredentialingRepository credentialingRepository)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<CredenciamentoPendenteResumo>>> ExecuteAsync(
        int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<CredenciamentoPendenteResumo>>.Fail(ProfilesErrors.PaginacaoInvalida);

        var pendentes = await credentialingRepository.ListPendingAsync(
            pagina, tamanhoPagina, cancellationToken);

        var resumo = pendentes
            .Select(pendente => new CredenciamentoPendenteResumo(
                pendente.ProfessionalId,
                pendente.Nome,
                pendente.Email,
                pendente.NomeConselho,
                pendente.RegistroConselho,
                pendente.EnviadoEm,
                pendente.TotalReenvios,
                pendente.Especialidades))
            .ToList();

        return Result<PagedList<CredenciamentoPendenteResumo>>.Ok(
            new PagedList<CredenciamentoPendenteResumo>(
                resumo,
                pendentes.TotalCount,
                pendentes.PageNumber,
                pendentes.PageSize));
    }
}
