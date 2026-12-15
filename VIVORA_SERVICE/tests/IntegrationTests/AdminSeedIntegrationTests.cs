using System.Net;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// Seed do primeiro administrador (ADR-0007 D7, HU-005): a conta nasce na subida a partir da
/// configuração (Admin:Nome/Email/Senha — segredo só por ambiente, nunca em log), é
/// idempotente por e-mail e emite o papel admin na sessão. Sem configuração completa nenhum
/// admin é criado; configuração parcial é erro operacional e derruba a subida — nunca um
/// admin silenciosamente ausente nem senha fraca aceita.
/// </summary>
[Collection("vivora-api")]
public sealed class AdminSeedIntegrationTests
{
    private const string SessoesPath = "/api/identidade/sessoes";
    private const string SenhaAdmin = "senha-admin-123";

    private readonly VivoraPostgresFixture _postgres;

    public AdminSeedIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_PermitirLoginComPapelAdmin_QuandoSeedConfiguradoNaSubida()
    {
        var email = $"admin-{Guid.NewGuid():N}@vivora.test";
        using var factory = CriarFactoryComSeed(email);
        var client = factory.CreateClient();

        var resposta = await LogarAsync(client, email, SenhaAdmin);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var usuario = payload.RootElement.GetProperty("usuario");
        Assert.Equal("admin", usuario.GetProperty("papel").GetString());
        Assert.Equal(email, usuario.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Deve_NegarLogin_QuandoSeedNaoConfigurado()
    {
        var email = $"admin-ausente-{Guid.NewGuid():N}@vivora.test";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await LogarAsync(client, email, SenhaAdmin);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("credenciais-invalidas", payload.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Deve_ManterContaUnica_QuandoSeedExecutaNovamente()
    {
        var email = $"admin-idem-{Guid.NewGuid():N}@vivora.test";

        using (var primeiraFactory = CriarFactoryComSeed(email))
        {
            _ = primeiraFactory.CreateClient();
        }

        using var segundaFactory = CriarFactoryComSeed(email);
        var client = segundaFactory.CreateClient();
        var resposta = await LogarAsync(client, email, SenhaAdmin);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT COUNT(*) FROM users u JOIN admins a ON a.id = u.id WHERE u.email = @email
            """, connection);
        command.Parameters.AddWithValue("email", email);
        var total = await command.ExecuteScalarAsync();

        Assert.Equal(1L, (long)total!);
    }

    [Fact]
    public void Deve_FalharSubida_QuandoConfiguracaoDoAdminForParcial()
    {
        using var factory = new VivoraApiFactory(
            _postgres.ConnectionString,
            new Dictionary<string, string?>
            {
                ["Admin:Email"] = $"admin-parcial-{Guid.NewGuid():N}@vivora.test",
            });

        Assert.ThrowsAny<InvalidOperationException>(() => factory.CreateClient());
    }

    private VivoraApiFactory CriarFactoryComSeed(string email) => new(
        _postgres.ConnectionString,
        new Dictionary<string, string?>
        {
            ["Admin:Nome"] = "Administradora do Sistema",
            ["Admin:Email"] = email,
            ["Admin:Senha"] = SenhaAdmin,
        });

    private static async Task<HttpResponseMessage> LogarAsync(
        HttpClient client, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { email, senha });
        return await client.PostAsync(
            SessoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }
}
