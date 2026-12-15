using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Application.Catalog.Errors;
using Vivora.Application.Catalog.Repositories;
using Vivora.Application.Catalog.Responses;

namespace Vivora.Application.Catalog.UseCases;

/// <summary>
/// Listagem pública do catálogo de especialidades (HU-003): alimenta o seletor do cadastro de
/// profissional e, depois, a busca (HU-006). Paginação validada aqui (Premissa V: página ≥ 1,
/// tamanho 1..100) — o repositório nunca recebe pedido fora da faixa; a ordenação determinística
/// é do repositório, que conhece a intenção de negócio.
/// </summary>
public sealed class ListSpecialties(ISpecialtyRepository specialtyRepository)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<EspecialidadeResumo>>> ExecuteAsync(
        int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<EspecialidadeResumo>>.Fail(CatalogErrors.PaginacaoInvalida);

        var especialidades = await specialtyRepository.ListActiveAsync(
            pagina, tamanhoPagina, cancellationToken);

        var resumo = especialidades
            .Select(especialidade => new EspecialidadeResumo(
                especialidade.Id, especialidade.Code, especialidade.Name))
            .ToList();

        return Result<PagedList<EspecialidadeResumo>>.Ok(
            new PagedList<EspecialidadeResumo>(
                resumo,
                especialidades.TotalCount,
                especialidades.PageNumber,
                especialidades.PageSize));
    }
}
