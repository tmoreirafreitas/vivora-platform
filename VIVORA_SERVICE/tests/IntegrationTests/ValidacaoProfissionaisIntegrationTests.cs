using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-005 — validação de cadastros pelo administrador (AC1, AC2, AC3, AC5, AC6): a fila lista
/// os cadastros pendentes com os dados declarados em ordem de envio (FIFO, paginada); aprovar
/// publica o perfil na busca (publicação derivada da HU-004); rejeitar exige motivo, o motivo
/// chega ao profissional e a conta segue utilizável enquanto a publicação fica bloqueada.
/// A fila e as expressões de análise são só do papel admin — paciente e profissional recebem
/// 403, anônimo 401 (ADR-0007 item 7a), e credenciamento inexistente ou já analisado sai
/// pelo erro tipado, nunca por exceção.
/// </summary>
[Collection("vivora-api")]
public sealed class ValidacaoProfissionaisIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string SessoesPath = "/api/identidade/sessoes";
    private const string CredenciamentoAtualPath = "/api/profissionais/credenciamento-atual";
    private const string MeuPerfilPath = "/api/profissionais/meu-perfil";
    private const string FilaPendentesPath = "/api/administracao/credenciamentos/pendentes";
    private const string ReenviarCredenciamentoPath = "/api/profissionais/meu-credenciamento/reenviar";
    private const string SenhaPadrao = "senha-forte-123";
    private const string SenhaAdmin = "senha-admin-123";

    private readonly VivoraPostgresFixture _postgres;

    public ValidacaoProfissionaisIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    // ── AC1: a fila do administrador ───────────────────────────────────────────────

    [Fact]
    public async Task Deve_ListarPendenteComDadosDeclarados_QuandoAdminConsultaAFila()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);
        var (_, profissionalId) = await CadastrarProfissionalAsync(
            client, $"fila-{Guid.NewGuid():N}@exemplo.com", "CRP", "06/123456");

        var pendente = await BuscarNaFilaAsync(client, tokenAdmin, profissionalId);

        Assert.NotNull(pendente);
        Assert.Equal("Dra. Ana Souza", pendente!.Value.GetProperty("nome").GetString());
        Assert.EndsWith("@exemplo.com", pendente.Value.GetProperty("email").GetString());
        Assert.Equal("CRP", pendente.Value.GetProperty("nomeConselho").GetString());
        Assert.Equal("06/123456", pendente.Value.GetProperty("registroConselho").GetString());
        Assert.Contains(
            "Cardiologia",
            pendente.Value.GetProperty("especialidades").EnumerateArray()
                .Select(especialidade => especialidade.GetString()));
        Assert.Equal(0, pendente.Value.GetProperty("totalReenvios").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(pendente.Value.GetProperty("enviadoEm").GetString()));

        // FIFO: a página inteira vem em ordem de envio não decrescente (mais antigos primeiro).
        var primeiraPagina = await ConsultarFilaAsync(client, tokenAdmin, pagina: 1, tamanhoPagina: 100);
        var envios = primeiraPagina
            .GetProperty("itens").EnumerateArray()
            .Select(item => DateTimeOffset.Parse(item.GetProperty("enviadoEm").GetString()!))
            .ToList();
        Assert.Equal(envios.OrderBy(envio => envio), envios);
    }

    [Fact]
    public async Task Deve_NegarFila_QuandoUsuarioForPaciente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var tokenPaciente = await CadastrarPacienteAsync(client, $"paciente-{Guid.NewGuid():N}@exemplo.com");

        var resposta = await ConsultarFilaComTokenAsync(client, tokenPaciente);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_NegarFila_QuandoUsuarioForProfissional()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var (tokenProfissional, _) = await CadastrarProfissionalAsync(
            client, $"profissional-{Guid.NewGuid():N}@exemplo.com", "CRM", "654321-MS");

        var resposta = await ConsultarFilaComTokenAsync(client, tokenProfissional);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_NegarFilaSemAccess_QuandoRequisicaoForAnonima()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.GetAsync(FilaPendentesPath);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RecusarPaginacaoInvalida_QuandoPaginaForZero()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);

        var resposta = await ConsultarFilaComTokenAsync(client, tokenAdmin, pagina: 0);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("paginacao-invalida", payload.RootElement.GetProperty("type").GetString());
    }

    // ── AC2: aprovar publica ───────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_AprovarCredenciamento_QuandoAdminAnalisaPendente()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var (tokenProfissional, profissionalId) = await CadastrarProfissionalAsync(
            client, $"aprova-{Guid.NewGuid():N}@exemplo.com", "CRM", "123456-MS");
        await CompletarPerfilAsync(client, tokenProfissional);

        Assert.Equal(HttpStatusCode.NotFound, (await ConsultarPerfilPublicoAsync(client, profissionalId)).StatusCode);

        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);
        var resposta = await PostComTokenAsync(client, PathAprovar(profissionalId), tokenAdmin, corpo: null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using (var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()))
        {
            Assert.Equal("approved", payload.RootElement.GetProperty("statusCredenciamento").GetString());
        }

        var credenciamento = await ConsultarCredenciamentoAsync(client, tokenProfissional);
        Assert.Equal("approved", credenciamento.GetProperty("statusCredenciamento").GetString());
        Assert.Equal(HttpStatusCode.OK, (await ConsultarPerfilPublicoAsync(client, profissionalId)).StatusCode);
    }

    [Fact]
    public async Task Deve_RecusarAprovacao_QuandoCredenciamentoJaFoiAnalisado()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var (_, profissionalId) = await CadastrarProfissionalAsync(
            client, $"duplo-{Guid.NewGuid():N}@exemplo.com", "CRM", "222222-MS");

        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);
        var primeira = await PostComTokenAsync(client, PathAprovar(profissionalId), tokenAdmin, corpo: null);
        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);

        var segunda = await PostComTokenAsync(client, PathAprovar(profissionalId), tokenAdmin, corpo: null);

        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        using var payload = JsonDocument.Parse(await segunda.Content.ReadAsStringAsync());
        Assert.Equal("credenciamento-nao-pendente", payload.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Deve_Devolver404_QuandoAdminAnalisaProfissionalInexistente()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);

        var resposta = await PostComTokenAsync(client, PathAprovar(Guid.NewGuid()), tokenAdmin, corpo: null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("credenciamento-nao-encontrado", payload.RootElement.GetProperty("type").GetString());
    }

    // ── AC3/AC5: rejeitar com motivo; a conta segue utilizável ────────────────────

    [Fact]
    public async Task Deve_RejeitarComMotivo_QuandoAdminAnalisaPendente()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var email = $"rejeita-{Guid.NewGuid():N}@exemplo.com";
        var (tokenProfissional, profissionalId) = await CadastrarProfissionalAsync(client, email, "CRM", "333333-MS");
        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);

        var resposta = await RejeitarAsync(client, tokenAdmin, profissionalId, "Registro não localizado no conselho.");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var credenciamento = await ConsultarCredenciamentoAsync(client, tokenProfissional);
        Assert.Equal("rejected", credenciamento.GetProperty("statusCredenciamento").GetString());
        Assert.Equal(
            "Registro não localizado no conselho.",
            credenciamento.GetProperty("motivoRejeicao").GetString());

        // AC5: rejeitado continua usando a plataforma (login novo funciona) — só não publica.
        var login = await LogarAsync(client, email, SenhaPadrao);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ConsultarPerfilPublicoAsync(client, profissionalId)).StatusCode);
    }

    [Fact]
    public async Task Deve_RecusarRejeicao_QuandoMotivoForVazioOuSoEspacos()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var (tokenProfissional, profissionalId) = await CadastrarProfissionalAsync(
            client, $"motivo-{Guid.NewGuid():N}@exemplo.com", "CRM", "444444-MS");
        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);

        var resposta = await RejeitarAsync(client, tokenAdmin, profissionalId, "   ");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var credenciamento = await ConsultarCredenciamentoAsync(client, tokenProfissional);
        Assert.Equal("pending", credenciamento.GetProperty("statusCredenciamento").GetString());
    }

    [Fact]
    public async Task Deve_RecusarRejeicao_QuandoMotivoExcedeQuinhentosCaracteres()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var (tokenProfissional, profissionalId) = await CadastrarProfissionalAsync(
            client, $"longo-{Guid.NewGuid():N}@exemplo.com", "CRM", "555555-MS");
        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);

        var resposta = await RejeitarAsync(client, tokenAdmin, profissionalId, new string('a', 501));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var credenciamento = await ConsultarCredenciamentoAsync(client, tokenProfissional);
        Assert.Equal("pending", credenciamento.GetProperty("statusCredenciamento").GetString());
    }

    [Fact]
    public async Task Deve_ManterContaUtilizavel_QuandoProfissionalEstaPendente()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var email = $"ac5-{Guid.NewGuid():N}@exemplo.com";
        var (_, profissionalId) = await CadastrarProfissionalAsync(client, email, "CRM", "666666-MS");

        var login = await LogarAsync(client, email, SenhaPadrao);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ConsultarPerfilPublicoAsync(client, profissionalId)).StatusCode);
    }

    [Fact]
    public async Task Deve_NegarAprovacao_QuandoUsuarioNaoForAdmin()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var (tokenProfissional, profissionalId) = await CadastrarProfissionalAsync(
            client, $"nega-aprova-{Guid.NewGuid():N}@exemplo.com", "CRM", "777777-MS");

        var resposta = await PostComTokenAsync(client, PathAprovar(profissionalId), tokenProfissional, corpo: null);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    // ── AC4: corrigir e reenviar volta à fila como pendente ───────────────────────

    [Fact]
    public async Task Deve_ReenviarCredenciamentoRejeitado_QuandoProfissionalCorrigeOsDados()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var (tokenProfissional, profissionalId) = await CadastrarProfissionalAsync(
            client, $"reenvia-{Guid.NewGuid():N}@exemplo.com", "CRM", "888888-MS");
        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);

        var rejeicao = await RejeitarAsync(client, tokenAdmin, profissionalId, "Registro não localizado no conselho.");
        Assert.Equal(HttpStatusCode.OK, rejeicao.StatusCode);

        var reenvio = await ReenviarAsync(client, tokenProfissional, "CRM-MS", "888888-MS");

        Assert.Equal(HttpStatusCode.OK, reenvio.StatusCode);
        var credenciamento = await ConsultarCredenciamentoAsync(client, tokenProfissional);
        Assert.Equal("pending", credenciamento.GetProperty("statusCredenciamento").GetString());
        Assert.Equal("CRM-MS", credenciamento.GetProperty("nomeConselho").GetString());
        Assert.Equal("888888-MS", credenciamento.GetProperty("registroConselho").GetString());
        Assert.Equal(JsonValueKind.Null, credenciamento.GetProperty("motivoRejeicao").ValueKind);

        // De volta à fila como pendente, agora como primeiro reenvio.
        var pendente = await BuscarNaFilaAsync(client, tokenAdmin, profissionalId);
        Assert.NotNull(pendente);
        Assert.Equal(1, pendente!.Value.GetProperty("totalReenvios").GetInt32());
        Assert.Equal("CRM-MS", pendente.Value.GetProperty("nomeConselho").GetString());

        // E pode ser aprovado na nova análise.
        var aprovacao = await PostComTokenAsync(client, PathAprovar(profissionalId), tokenAdmin, corpo: null);
        Assert.Equal(HttpStatusCode.OK, aprovacao.StatusCode);
        var depois = await ConsultarCredenciamentoAsync(client, tokenProfissional);
        Assert.Equal("approved", depois.GetProperty("statusCredenciamento").GetString());
    }

    [Fact]
    public async Task Deve_RecusarReenvio_QuandoCredenciamentoEstaPendente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var (tokenProfissional, _) = await CadastrarProfissionalAsync(
            client, $"reenvia-pendente-{Guid.NewGuid():N}@exemplo.com", "CRM", "999999-MS");

        var resposta = await ReenviarAsync(client, tokenProfissional, "CRM-MS", "999999-MS");

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("credenciamento-nao-rejeitado", payload.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Deve_RecusarReenvio_QuandoCredenciamentoEstaAprovado()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var (tokenProfissional, profissionalId) = await CadastrarProfissionalAsync(
            client, $"reenvia-aprovado-{Guid.NewGuid():N}@exemplo.com", "CRM", "101010-MS");
        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);
        var aprovacao = await PostComTokenAsync(client, PathAprovar(profissionalId), tokenAdmin, corpo: null);
        Assert.Equal(HttpStatusCode.OK, aprovacao.StatusCode);

        var resposta = await ReenviarAsync(client, tokenProfissional, "CRM-MS", "101010-MS");

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_NegarReenvio_QuandoUsuarioForPaciente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var tokenPaciente = await CadastrarPacienteAsync(client, $"paciente-reenvia-{Guid.NewGuid():N}@exemplo.com");

        var resposta = await ReenviarAsync(client, tokenPaciente, "CRM-MS", "111111-MS");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_NegarReenvioSemAccess_QuandoRequisicaoForAnonima()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var corpo = JsonSerializer.Serialize(new { nomeConselho = "CRM-MS", registroConselho = "111111-MS" });

        var resposta = await client.PostAsync(
            ReenviarCredenciamentoPath, new StringContent(corpo, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RecusarReenvio_QuandoConselhoCorrigidoForVazio()
    {
        var emailAdmin = NovoEmailAdmin();
        using var factory = CriarFactoryComAdmin(emailAdmin);
        var client = factory.CreateClient();
        var (tokenProfissional, profissionalId) = await CadastrarProfissionalAsync(
            client, $"reenvia-vazio-{Guid.NewGuid():N}@exemplo.com", "CRM", "121212-MS");
        var tokenAdmin = await ObterTokenAdminAsync(client, emailAdmin);
        var rejeicao = await RejeitarAsync(client, tokenAdmin, profissionalId, "Registro ilegível.");
        Assert.Equal(HttpStatusCode.OK, rejeicao.StatusCode);

        var resposta = await ReenviarAsync(client, tokenProfissional, "   ", "121212-MS");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var credenciamento = await ConsultarCredenciamentoAsync(client, tokenProfissional);
        Assert.Equal("rejected", credenciamento.GetProperty("statusCredenciamento").GetString());
    }

    // ── helpers ────────────────────────────────────────────────────────────────────

    private static string NovoEmailAdmin() => $"admin-{Guid.NewGuid():N}@vivora.test";

    private static string PathAprovar(Guid profissionalId) =>
        $"/api/administracao/credenciamentos/{profissionalId}/aprovar";

    private static string PathRejeitar(Guid profissionalId) =>
        $"/api/administracao/credenciamentos/{profissionalId}/rejeitar";

    private VivoraApiFactory CriarFactoryComAdmin(string emailAdmin) => new(
        _postgres.ConnectionString,
        new Dictionary<string, string?>
        {
            ["Admin:Nome"] = "Administradora do Sistema",
            ["Admin:Email"] = emailAdmin,
            ["Admin:Senha"] = SenhaAdmin,
        });

    private static async Task<string> ObterTokenAdminAsync(HttpClient client, string emailAdmin)
    {
        var login = await LogarAsync(client, emailAdmin, SenhaAdmin);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var payload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("accessToken").GetString()!;
    }

    private async Task<(string AccessToken, Guid ProfissionalId)> CadastrarProfissionalAsync(
        HttpClient client, string email, string nomeConselho, string registroConselho)
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Dra. Ana Souza",
            email,
            senha = SenhaPadrao,
            nomeConselho,
            registroConselho,
            especialidades = new[] { cardiologiaId },
        });
        var resposta = await client.PostAsync(
            CadastroProfissionalPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        var profissionalId = raiz.GetProperty("usuario").GetProperty("id").GetGuid();
        return (raiz.GetProperty("accessToken").GetString()!, profissionalId);
    }

    private static async Task<string> CadastrarPacienteAsync(HttpClient client, string email)
    {
        var corpo = JsonSerializer.Serialize(new { nome = "Paciente Teste", email, senha = SenhaPadrao });
        var resposta = await client.PostAsync(
            CadastroPacientePath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("accessToken").GetString()!;
    }

    private async Task CompletarPerfilAsync(HttpClient client, string tokenProfissional)
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            especialidades = new[] { cardiologiaId },
            cidade = "Campo Grande",
            regiao = "Centro",
            endereco = "Rua das Flores, 100",
        });
        var pedido = new HttpRequestMessage(HttpMethod.Put, MeuPerfilPath)
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", tokenProfissional) },
        };
        var resposta = await client.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static async Task<HttpResponseMessage> LogarAsync(
        HttpClient client, string email, string senha)
    {
        var corpo = JsonSerializer.Serialize(new { email, senha });
        return await client.PostAsync(
            SessoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<JsonElement> ConsultarCredenciamentoAsync(
        HttpClient client, string tokenProfissional)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Get, CredenciamentoAtualPath)
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", tokenProfissional) },
        };
        var resposta = await client.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.Clone();
    }

    private Task<HttpResponseMessage> ConsultarPerfilPublicoAsync(HttpClient client, Guid profissionalId) =>
        client.GetAsync($"/api/profissionais/{profissionalId}/perfil-publico");

    private static async Task<JsonElement> ConsultarFilaAsync(
        HttpClient client, string tokenAdmin, int pagina, int tamanhoPagina)
    {
        var resposta = await ConsultarFilaComTokenAsync(client, tokenAdmin, pagina, tamanhoPagina);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.Clone();
    }

    private static async Task<JsonElement?> BuscarNaFilaAsync(
        HttpClient client, string tokenAdmin, Guid profissionalId)
    {
        for (var pagina = 1; pagina <= 10; pagina++)
        {
            var raiz = await ConsultarFilaAsync(client, tokenAdmin, pagina, tamanhoPagina: 100);
            foreach (var item in raiz.GetProperty("itens").EnumerateArray())
            {
                if (item.GetProperty("profissionalId").GetGuid() == profissionalId)
                    return item.Clone();
            }

            if (!raiz.GetProperty("temProximaPagina").GetBoolean())
                return null;
        }

        return null;
    }

    private static Task<HttpResponseMessage> ConsultarFilaComTokenAsync(
        HttpClient client, string? token, int pagina = 1, int tamanhoPagina = 10)
    {
        var pedido = new HttpRequestMessage(
            HttpMethod.Get, $"{FilaPendentesPath}?pagina={pagina}&tamanhoPagina={tamanhoPagina}");
        if (token is not null)
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(pedido);
    }

    private static async Task<HttpResponseMessage> PostComTokenAsync(
        HttpClient client, string path, string token, object? corpo)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) },
        };
        if (corpo is not null)
        {
            pedido.Content = new StringContent(
                JsonSerializer.Serialize(corpo), Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(pedido);
    }

    private static Task<HttpResponseMessage> RejeitarAsync(
        HttpClient client, string tokenAdmin, Guid profissionalId, string motivo) =>
        PostComTokenAsync(client, PathRejeitar(profissionalId), tokenAdmin, new { motivo });

    private static Task<HttpResponseMessage> ReenviarAsync(
        HttpClient client, string tokenProfissional, string nomeConselho, string registroConselho) =>
        PostComTokenAsync(
            client, ReenviarCredenciamentoPath, tokenProfissional,
            new { nomeConselho, registroConselho });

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
