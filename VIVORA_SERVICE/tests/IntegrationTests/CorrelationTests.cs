using System.Net.Http.Headers;

namespace Vivora.IntegrationTests;

/// <summary>
/// Correlação W3C (ADR-0010, Premissa VI [B]): a resposta sempre devolve o traceparent
/// da atividade — gerado quando a requisição não trazia um, com o mesmo trace-id quando trazia.
/// </summary>
[Collection("vivora-api")]
public sealed class CorrelationTests
{
    private const string TraceparentPattern = @"^00-[0-9a-f]{32}-[0-9a-f]{16}-[0-9a-f]{2}$";
    private const string TraceparentHeader = "traceparent";

    private readonly VivoraApiFactory _factory = new("unused-in-these-tests");

    [Fact]
    public async Task Deve_DevolverTraceparentGerado_QuandoRequisicaoNaoTiverCabecalhoDeCorrelacao()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        var traceparent = Assert.Single(response.Headers.GetValues(TraceparentHeader));
        Assert.Matches(TraceparentPattern, traceparent);
    }

    [Fact]
    public async Task Deve_ManterOMesmoTraceId_QuandoRequisicaoTiverCabecalhoTraceparentValido()
    {
        const string traceId = "8a3f7c2d9e1b4a05b6c7d8e9f0a1b2c3";
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.TryAddWithoutValidation(
            TraceparentHeader, $"00-{traceId}-00f067aa0ba902b7-01");

        var response = await _factory.CreateClient().SendAsync(request);

        var traceparent = Assert.Single(response.Headers.GetValues(TraceparentHeader));
        Assert.Matches(TraceparentPattern, traceparent);
        Assert.Contains($"-{traceId}-", traceparent);
    }
}
