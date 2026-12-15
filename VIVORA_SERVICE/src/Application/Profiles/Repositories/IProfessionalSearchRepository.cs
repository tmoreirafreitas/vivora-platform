using Vivora.Application.Kernel;

namespace Vivora.Application.Profiles.Repositories;

/// <summary>
/// Leitura da busca pública de profissionais (HU-006, DER §Vistas): só profissionais
/// publicados — credenciamento aprovado, local cadastrado e especialidade vinculada —
/// que atendem à especialidade pedida. O refinamento por localidade é um único termo
/// (decisão de produto) casado por token via full-text search (ADR-0015): todos os
/// lexemas do termo precisam constar, pela raiz morfológica em português e sem
/// distinção de acento, na cidade OU na região do atendimento. A consulta pagina na origem (Premissa V) com
/// ordenação determinística por nome de exibição (desempate pelo identificador).
/// </summary>
public interface IProfessionalSearchRepository
{
    /// <summary>
    /// Publicados que atendem à especialidade e — havendo termo — cuja cidade ou região
    /// casa com ele token a token (full-text search), em nome A–Z, paginados na origem.
    /// </summary>
    Task<PagedList<ProfissionalEncontradoLeitura>> SearchAsync(
        Guid specialtyId, string? localidade, int pageNumber, int pageSize, CancellationToken cancellationToken);
}
