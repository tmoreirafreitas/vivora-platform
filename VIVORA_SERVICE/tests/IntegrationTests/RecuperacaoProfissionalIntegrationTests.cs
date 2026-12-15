using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Vivora.Domain.Identity;
using Vivora.Domain.Notifications;

namespace Vivora.IntegrationTests;

/// <summary>
/// AC5 (HU-003): o profissional pendente de validação recupera o acesso pelo mesmo fluxo da
/// HU-002 — os endpoints de recuperação são agnósticos de papel (ADR-0007 item 6) e este teste
/// prova o caminho completo para uma conta profissional: solicitação genérica (202 sem
/// enumerar), e-mail de recuperação emitido na mesma transação (outbox com a capacidade do
/// link), redefinição de uso único e revogação de todas as sessões anteriores (SEG-A10) —
/// a senha nova autentica como profissional, a antiga não.
/// </summary>
[Collection("vivora-api")]
public sealed class RecuperacaoProfissionalIntegrationTests
{
    private const string CadastroPath = "/api/profissionais";
    private const string SessoesPath = "/api/identidade/sessoes";
    private const string RecuperacaoPath = "/api/identidade/recuperacao";
    private const string RedefinicaoPath = "/api/identidade/recuperacao/redefinicao";

    private readonly VivoraPostgresFixture _postgres;

    public RecuperacaoProfissionalIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_RedefinirSenhaDoProfissional_QuandoSolicitarRecuperacaoERedefinirPeloLink()
    {
        var email = $"recupera-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastro = await CadastrarProfissionalAsync(client, email);
        using var cadastroPayload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var usuarioId = Guid.Parse(cadastroPayload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!);

        var solicitacao = await client.PostAsync(
            RecuperacaoPath,
            new StringContent(
                JsonSerializer.Serialize(new { email }),
                Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Accepted, solicitacao.StatusCode);

        // A capacidade crua do link vive só no payload do outbox (ADR-0009 item 9) — é o que
        // o worker compõe no e-mail; o hash sozinho mora em password_reset_tokens.
        string valorToken;
        await using (var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString))
        {
            var notificacao = await contexto.Set<Notification>()
                .Where(n => n.RecipientUserId == usuarioId && n.Event == "password_recovery")
                .OrderByDescending(n => n.CreatedAt)
                .FirstOrDefaultAsync();
            Assert.NotNull(notificacao);
            Assert.False(string.IsNullOrWhiteSpace(notificacao!.Payload));
            valorToken = notificacao.Payload!;
        }

        var redefinicao = await client.PostAsync(
            RedefinicaoPath,
            new StringContent(
                JsonSerializer.Serialize(new { email, token = valorToken, senha = "nova-senha-forte-1" }),
                Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.NoContent, redefinicao.StatusCode);

        // SEG-A10: todas as sessões anteriores caem na redefinição.
        await using var contexto2 = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var sessoes = await contexto2.Set<RefreshToken>()
            .Where(t => t.UserId == usuarioId)
            .ToListAsync();
        Assert.NotEmpty(sessoes);
        Assert.All(sessoes, sessao => Assert.NotNull(sessao.RevokedAt));

        var loginAntigo = await EntrarAsync(client, email, "senha-forte-123");
        Assert.Equal(HttpStatusCode.UnprocessableContent, loginAntigo.StatusCode);

        var loginNovo = await EntrarAsync(client, email, "nova-senha-forte-1");
        Assert.Equal(HttpStatusCode.OK, loginNovo.StatusCode);
        using var loginPayload = JsonDocument.Parse(await loginNovo.Content.ReadAsStringAsync());
        Assert.Equal("profissional",
            loginPayload.RootElement.GetProperty("usuario").GetProperty("papel").GetString());
    }

    private async Task<HttpResponseMessage> CadastrarProfissionalAsync(HttpClient client, string email)
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Dra. Ana Souza",
            email,
            senha = "senha-forte-123",
            nomeConselho = "CRM",
            registroConselho = "123456-MS",
            especialidades = new[] { cardiologiaId },
        });
        return await client.PostAsync(
            CadastroPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> EntrarAsync(HttpClient client, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { email, senha });
        return await client.PostAsync(
            SessoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private async Task<Guid> BuscarSpecialtyIdPorCodeAsync(string code)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT id FROM specialties WHERE code = @code", connection);
        command.Parameters.AddWithValue("code", code);
        var id = await command.ExecuteScalarAsync();
        Assert.NotNull(id);
        return (Guid)id!;
    }
}
