namespace Vivora.Application.Kernel;

/// <summary>
/// Resultado paginado validado (Premissa V da
/// constituição): carrega só os itens da página e expõe os metadados de navegação
/// calculados sobre a contagem total com os mesmos filtros, independentemente da
/// página. Tipo transversal — mora no núcleo comum (Premissa IV).
/// </summary>
public sealed class PagedList<T>(
    IReadOnlyList<T> items,
    int count,
    int pageNumber,
    int pageSize) : List<T>(items ?? throw new ArgumentNullException(nameof(items)))
{
    public int TotalCount { get; } =
        count >= 0 ? count : throw new ArgumentOutOfRangeException(nameof(count));

    public int PageNumber { get; } =
        pageNumber > 0 ? pageNumber : throw new ArgumentOutOfRangeException(nameof(pageNumber));

    public int PageSize { get; } =
        pageSize > 0 ? pageSize : throw new ArgumentOutOfRangeException(nameof(pageSize));

    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPreviousPage => PageNumber > 1;

    public bool HasNextPage => PageNumber < TotalPages;
}
