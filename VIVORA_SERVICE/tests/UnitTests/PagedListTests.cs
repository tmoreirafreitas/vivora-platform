using Vivora.Application.Kernel;

namespace Vivora.UnitTests;

/// <summary>
/// Contrato da `PagedList&lt;T&gt;` (Premissa V da
/// constituição): resultado paginado validado — itens da página + metadados de
/// navegação calculados sobre a contagem total filtrada, nunca sobre a página.
/// </summary>
public sealed class PagedListTests
{
    [Fact]
    public void Deve_ExporMetadadosDeNavegacao_QuandoPaginaIntermediariaEhValida()
    {
        var pagina = new PagedList<int>([11, 12], count: 25, pageNumber: 2, pageSize: 10);

        Assert.Equal([11, 12], pagina);
        Assert.Equal(25, pagina.TotalCount);
        Assert.Equal(2, pagina.PageNumber);
        Assert.Equal(10, pagina.PageSize);
        Assert.Equal(3, pagina.TotalPages);
        Assert.True(pagina.HasPreviousPage);
        Assert.True(pagina.HasNextPage);
    }

    [Fact]
    public void Deve_CalcularTotalPagesEIndicadores_QuandoTotalEhZero()
    {
        var pagina = new PagedList<int>([], count: 0, pageNumber: 1, pageSize: 10);

        Assert.Empty(pagina);
        Assert.Equal(0, pagina.TotalPages);
        Assert.False(pagina.HasPreviousPage);
        Assert.False(pagina.HasNextPage);
    }

    [Fact]
    public void Deve_RepresentarPaginaAlemDoFim_QuandoPaginaEPosteriorAoTotal()
    {
        var pagina = new PagedList<int>([], count: 5, pageNumber: 3, pageSize: 10);

        Assert.Empty(pagina);
        Assert.Equal(1, pagina.TotalPages);
        Assert.True(pagina.HasPreviousPage);
        Assert.False(pagina.HasNextPage);
    }

    [Fact]
    public void Deve_LancarArgumentNull_QuandoItensForemNulos()
    {
        Assert.Throws<ArgumentNullException>(() => new PagedList<int>(null!, count: 0, pageNumber: 1, pageSize: 10));
    }

    [Fact]
    public void Deve_LancarArgumentOutOfRange_QuandoContagemForNegativa()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PagedList<int>([], count: -1, pageNumber: 1, pageSize: 10));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-1, 10)]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    public void Deve_LancarArgumentOutOfRange_QuandoPaginaOuTamanhoNaoForemPositivos(int pageNumber, int pageSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PagedList<int>([], count: 0, pageNumber, pageSize));
    }
}
