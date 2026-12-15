using Vivora.Application.Kernel;
using Microsoft.EntityFrameworkCore;
using Vivora.Application.Catalog.Repositories;
using Vivora.Domain.Catalog;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Catalog.Repositories;

/// <summary>
/// Repositório de leitura do catálogo (DER §1.3): só especialidades ativas, ordenadas por nome
/// com code como desempate — ordenação determinística entre páginas (Premissa V). AsNoTracking:
/// ninguém altera o catálogo pelo fluxo do usuário. Paginação e contagem na origem
/// (PagedQueryExtensions), nunca em memória sobre a tabela inteira.
/// </summary>
internal sealed class SpecialtyRepository(VivoraDbContext context) : ISpecialtyRepository
{
    public Task<PagedList<Specialty>> ListActiveAsync(
        int pageNumber, int pageSize, CancellationToken cancellationToken) =>
        context.Set<Specialty>()
            .AsNoTracking()
            .Where(specialty => specialty.Active)
            .OrderBy(specialty => specialty.Name)
            .ThenBy(specialty => specialty.Code)
            .ToPagedListAsync(pageNumber, pageSize, cancellationToken);

    /// <summary>
    /// Busca em lote pelos ids pedidos, só ativas (AsNoTracking — leitura pura). O conjunto é
    /// o da própria requisição, já limitado pela validação da borda.
    /// </summary>
    public async Task<IReadOnlyList<Specialty>> GetActiveByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await context.Set<Specialty>()
            .AsNoTracking()
            .Where(specialty => specialty.Active && ids.Contains(specialty.Id))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Busca em lote pelos ids pedidos, sem filtrar ativas (AsNoTracking — leitura pura de
    /// exibição), na mesma ordenação determinística da listagem.
    /// </summary>
    public async Task<IReadOnlyList<Specialty>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await context.Set<Specialty>()
            .AsNoTracking()
            .Where(specialty => ids.Contains(specialty.Id))
            .OrderBy(specialty => specialty.Name)
            .ThenBy(specialty => specialty.Code)
            .ToListAsync(cancellationToken);
}
