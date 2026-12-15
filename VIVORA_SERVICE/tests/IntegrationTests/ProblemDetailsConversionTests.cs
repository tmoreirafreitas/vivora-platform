using System.Net;
using System.Text;
using System.Text.Json;
using Vivora.Api.Errors;

namespace Vivora.IntegrationTests;

/// <summary>
/// ADR-0008 regras 6 e 7 na borda HTTP: o conversor único transforma Result em ProblemDetails
/// (RFC 9457) com o status da tabela fixa, o handler único de falha técnica devolve 500
/// genérico sem pilha, sem detalhe interno e sem dado sensível, e os erros sem corpo do
/// próprio framework (401/403/404/405/429) saem como ProblemDetails pelo UseStatusCodePages.
/// Os endpoints de injeção só existem com FaultInjection:Enabled — este teste é o portão
/// que os exercita.
/// </summary>
[Collection("vivora-api")]
public sealed class ProblemDetailsConversionTests
{
    private const string AtualPath = "/api/identidade/sessoes/atual";
    private const string SessoesPath = "/api/identidade/sessoes";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string CredenciamentoAtualPath = "/api/profissionais/credenciamento-atual";
    private const string EspecialidadesPath = "/api/catalogo/especialidades";

    private readonly VivoraPostgresFixture _postgres;

    public ProblemDetailsConversionTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    private VivoraApiFactory CriarHostComFalhasHabilitadas() => new(
        _postgres.ConnectionString,
        new Dictionary<string, string?> { ["FaultInjection:Enabled"] = "true" });

    [Fact]
    public async Task Deve_DevolverConflict409ComCodigoEstavelEField_QuandoResultDeNegocioEstiverEmFalha()
    {
        using var factory = CriarHostComFalhasHabilitadas();
        var client = factory.CreateClient();

        var response = await client.GetAsync(FaultInjectionEndpoints.ConflictFaultPath);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = payload.RootElement;
        Assert.Equal("email-duplicado", root.GetProperty("type").GetString());
        Assert.Equal(409, root.GetProperty("status").GetInt32());
        Assert.Equal("Este e-mail já está em uso. Tente entrar ou recuperar o acesso.", root.GetProperty("detail").GetString());

        var errors = root.GetProperty("errors");
        Assert.Equal(1, errors.GetArrayLength());
        Assert.Equal("email", errors[0].GetProperty("field").GetString());
    }

    [Fact]
    public async Task Deve_Devolver500GenericoSemPilha_QuandoExcecaoTecnicaForLancada()
    {
        using var factory = CriarHostComFalhasHabilitadas();
        var client = factory.CreateClient();

        var response = await client.GetAsync(FaultInjectionEndpoints.TechnicalFaultPath);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await VerificarRespostaGenericaAsync(response);
    }

    [Fact]
    public async Task Deve_Devolver500GenericoSemPilha_QuandoInvarianteForVioladaPorErroDeProgramacao()
    {
        using var factory = CriarHostComFalhasHabilitadas();
        var client = factory.CreateClient();

        var response = await client.GetAsync(FaultInjectionEndpoints.InvariantFaultPath);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await VerificarRespostaGenericaAsync(response);
    }

    [Fact]
    public async Task Deve_Devolver500GenericoSemPilha_QuandoExcecaoInesperadaForLancada()
    {
        using var factory = CriarHostComFalhasHabilitadas();
        var client = factory.CreateClient();

        var response = await client.GetAsync(FaultInjectionEndpoints.UnexpectedFaultPath);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await VerificarRespostaGenericaAsync(response);
    }

    /// <summary>
    /// Erros que o framework produz sem corpo (rota inexistente, sem token, método
    /// errado, rejeição do limitador) saem pelo `UseStatusCodePages` como
    /// ProblemDetails do contrato — `detail` pt-BR genérico, sem vazar recurso
    /// negado (SEG-Z14) — em vez de resposta vazia.
    /// </summary>
    [Fact]
    public async Task Deve_DevolverProblemDetails404_QuandoRotaNaoExiste()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/rota-que-nao-existe");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await VerificarProblemDoFrameworkAsync(response, 404, "Recurso inexistente.");
    }

    [Fact]
    public async Task Deve_DevolverProblemDetails401_QuandoSessaoAtualSemToken()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var response = await client.GetAsync(AtualPath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await VerificarProblemDoFrameworkAsync(response, 401, "Não autenticado.");
    }

    [Fact]
    public async Task Deve_DevolverProblemDetails403_QuandoPapelNaoTemAcessoAoRecurso()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var accessToken = await CadastrarPacienteAsync(client);

        var pedido = new HttpRequestMessage(HttpMethod.Get, CredenciamentoAtualPath);
        pedido.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        var response = await client.SendAsync(pedido);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await VerificarProblemDoFrameworkAsync(response, 403, "Sem permissão para o recurso.");
    }

    [Fact]
    public async Task Deve_DevolverProblemDetails405_QuandoMetodoNaoPermitidoParaRota()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var response = await client.PostAsync(EspecialidadesPath, new StringContent("{}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        await VerificarProblemDoFrameworkAsync(response, 405, "Método não permitido para este recurso.");
    }

    [Fact]
    public async Task Deve_DevolverProblemDetails429ComRetryAfter_QuandoLimiteDeIpForExcedido()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        for (var tentativa = 1; tentativa <= 20; tentativa++)
        {
            var resposta = await LoginAsync(client, $"problema-429-{Guid.NewGuid():N}@exemplo.com");
            Assert.Equal(HttpStatusCode.UnprocessableContent, resposta.StatusCode);
        }

        var vigesimaPrimeira = await LoginAsync(client, $"problema-429-{Guid.NewGuid():N}@exemplo.com");

        Assert.Equal(HttpStatusCode.TooManyRequests, vigesimaPrimeira.StatusCode);
        var retryAfter = Assert.Single(vigesimaPrimeira.Headers.GetValues("Retry-After"));
        Assert.True(int.Parse(retryAfter) >= 1, $"Retry-After deve ser ≥ 1 segundo, veio {retryAfter}.");
        await VerificarProblemDoFrameworkAsync(vigesimaPrimeira, 429, "Muitas tentativas. Aguarde e tente novamente.");
    }

    private static async Task<string> CadastrarPacienteAsync(HttpClient client)
    {
        var email = $"problema-403-{Guid.NewGuid():N}@exemplo.com";
        var corpo = JsonSerializer.Serialize(new { nome = "Paciente Problema", email, senha = "senha-forte-123" });
        var resposta = await client.PostAsync(CadastroPacientePath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("accessToken ausente na resposta de cadastro.");
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email)
    {
        var corpo = JsonSerializer.Serialize(new { email, senha = "senha-errada-999" });
        return await client.PostAsync(SessoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    /// <summary>
    /// Contrato dos problemas automáticos do framework: mesmo envelope do erro de
    /// negócio (status numérico, `detail` presente para o `isProblema` do cliente
    /// e `errors` vazio) — sem campo novo para o frontend aprender.
    /// </summary>
    private static async Task VerificarProblemDoFrameworkAsync(
        HttpResponseMessage response, int statusEsperado, string detailEsperado)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = payload.RootElement;
        Assert.Equal(statusEsperado, root.GetProperty("status").GetInt32());
        Assert.Equal(detailEsperado, root.GetProperty("detail").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("type").GetString()));
        Assert.Equal(0, root.GetProperty("errors").GetArrayLength());
    }

    /// <summary>
    /// O 500 é o mesmo genérico para falha técnica, invariante violada e exceção
    /// inesperada: sem pilha de chamadas, sem nome de exceção, sem detalhe interno
    /// (Premissas VI e X [B]).
    /// </summary>
    private static async Task VerificarRespostaGenericaAsync(HttpResponseMessage response)
    {
        var corpo = await response.Content.ReadAsStringAsync();
        using var payload = JsonDocument.Parse(corpo);
        var root = payload.RootElement;

        Assert.Equal("falha-interna", root.GetProperty("type").GetString());
        Assert.Equal(TechnicalFailureHandler.GenericDetail, root.GetProperty("detail").GetString());
        Assert.Equal(0, root.GetProperty("errors").GetArrayLength());

        Assert.DoesNotContain("Exception", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("at Vivora", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("stack", corpo, StringComparison.OrdinalIgnoreCase);
    }
}