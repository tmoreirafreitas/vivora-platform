using System.Net;
using System.Text.Json;

namespace Vivora.IntegrationTests;

[Collection("vivora-api")]
public sealed class HealthEndpointTests
{
    private readonly VivoraPostgresFixture _postgres;

    public HealthEndpointTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_RetornarStatusOk_Com_StatusDoBanco_QuandoServidorEBancoEstiveremOnline()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ok", payload.RootElement.GetProperty("status").GetString());
        Assert.Equal("ok", payload.RootElement.GetProperty("database").GetString());
    }

    [Fact]
    public async Task Deve_RetornarServicoIndisponivel_QuandoConexaoComBancoEstiverInacessivel()
    {
        // porta 1 em localhost: recusa de conexão imediata, sem depender de timeout
        using var factory = new VivoraApiFactory(
            "Host=localhost;Port=1;Database=vivora;Username=vivora;Password=vivora");
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("unavailable", payload.RootElement.GetProperty("database").GetString());
    }
}
