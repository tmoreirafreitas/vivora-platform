using Vivora.Application.Kernel;
using Vivora.Domain.Catalog;

namespace Vivora.Application.Catalog.Repositories;

/// <summary>
/// Leitura do catálogo fixo de especialidades (DER §1.3): somente leitura — o módulo Catalog
/// não tem escrita pelo usuário. A listagem é paginada na origem com ordenação determinística
/// (Premissa V): nome, com o code como desempate.
/// </summary>
public interface ISpecialtyRepository
{
    /// <summary>Especialidades ativas da página pedida, com os metadados de navegação.</summary>
    Task<PagedList<Specialty>> ListActiveAsync(
        int pageNumber, int pageSize, CancellationToken cancellationToken);

    /// <summary>
    /// Especialidades ativas cujos ids estão no conjunto pedido (busca única, sem N+1):
    /// o caso de uso compara a contagem com o pedido para recusar qualquer id fora do
    /// catálogo ativo. Consulta limitada pelo próprio conjunto — nenhum volume sem limite.
    /// </summary>
    Task<IReadOnlyList<Specialty>> GetActiveByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Especialidades pelos ids pedidos, ativas ou não, ordenadas por nome (desempate:
    /// código) — leitura de exibição de vínculos já declarados (perfil do profissional):
    /// uma especialidade desativada depois do vínculo continua nomeando o perfil, sem
    /// poder ser escolhida de novo. Busca única pelo conjunto pedido, sem N+1.
    /// </summary>
    Task<IReadOnlyList<Specialty>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
