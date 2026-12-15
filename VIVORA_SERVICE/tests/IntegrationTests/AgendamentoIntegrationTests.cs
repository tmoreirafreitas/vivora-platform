using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-008 — agendar consulta: o paciente autenticado confirma um horário livre de profissional
/// publicado no mesmo ato (AC1), a disputa pelo mesmo horário resolve com erro tipado e nenhuma
/// consulta fantasma (AC2, inclusive sob concorrência real), a própria agenda sobreposta bloqueia
/// (AC3), o visitante é barrado (AC4) e o vínculo paciente–profissional nasce na operação (AC6).
/// A garantia dura de não-conflito é das EXCLUDE do banco (ADR-0005/DER §5) — o schema tem suíte
/// própria (AgendamentoSchemaIntegrationTests); aqui ela é exercitada pela borda HTTP.
/// </summary>
[Collection("vivora-api")]
public sealed class AgendamentoIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    private const string MinhasExcecoesPath = "/api/profissionais/minhas-excecoes";
    private const string HorariosLivresPathTemplate = "/api/profissionais/{0}/horarios-livres";

    private readonly VivoraPostgresFixture _postgres;

    public AgendamentoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    // ── confirmação imediata (AC1/AC6) ───────────────────────────────────────────

    [Fact]
    public async Task Deve_ConfirmarConsultaImediatamente_QuandoPacienteEscolherHorarioLivre()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();
        var inicioEsperado = Local(segunda, 8, 0);

        var resposta = await AgendarAsync(client, profissional.UsuarioId, Instalante(inicioEsperado));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var consulta = payload.RootElement;
        Assert.True(Guid.TryParse(consulta.GetProperty("id").GetString(), out var consultaId) && consultaId != Guid.Empty);
        Assert.Equal(profissional.UsuarioId, consulta.GetProperty("profissionalId").GetGuid());
        Assert.Equal(inicioEsperado, consulta.GetProperty("inicio").GetDateTimeOffset());
        Assert.Equal(inicioEsperado.AddMinutes(30), consulta.GetProperty("fim").GetDateTimeOffset());
        Assert.Equal("scheduled", consulta.GetProperty("status").GetString());

        // O horário deixa de estar livre para os outros (AC1).
        client.DefaultRequestHeaders.Authorization = null;
        var livres = await ObterHorariosLivresAsync(client, profissional.UsuarioId, segunda);
        Assert.Equal(3, livres.Total);
        Assert.DoesNotContain(livres.Itens, item =>
            item.GetProperty("inicio").GetDateTimeOffset() == inicioEsperado);
    }

    [Fact]
    public async Task Deve_CriarVinculoUnicoNaOperacao_QuandoSegundaConsultaForDoMesmoProfissional()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();

        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 8, 0)))).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 8, 30)))).StatusCode);

        // O vínculo nasce na primeira (AC6) e não se duplica na segunda.
        Assert.Equal(1, await ContarVinculosAsync(paciente.UsuarioId, profissional.UsuarioId));
        Assert.Equal(2, await ContarConsultasDoPacienteAsync(paciente.UsuarioId));
    }

    // ── disputa pelo mesmo horário (AC2) ─────────────────────────────────────────

    [Fact]
    public async Task Deve_RecusarComHorarioIndisponivel_QuandoOutroPacienteJaOcupouOHorario()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var primeiro = await CadastrarPacienteAsync(client);
        var segundo = await CadastrarPacienteAsync(client);
        var segunda = ProximaSegunda();
        var inicio = Instalante(Local(segunda, 8, 0));

        Autenticar(client, primeiro.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, inicio)).StatusCode);

        Autenticar(client, segundo.AccessToken);
        var disputa = await AgendarAsync(client, profissional.UsuarioId, inicio);

        await VerificarErroAsync(disputa, HttpStatusCode.Conflict, "horario-indisponivel");
        // Nenhuma consulta fantasma: só a do vencedor existe.
        Assert.Equal(1, await ContarConsultasDoProfissionalAsync(profissional.UsuarioId));
        Assert.Equal(0, await ContarConsultasDoPacienteAsync(segundo.UsuarioId));
    }

    [Fact]
    public async Task Deve_ConfirmarApenasUmAgendamento_QuandoDoisPacientesDisputaremSimultaneamente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var primeiro = await CadastrarPacienteAsync(client);
        var segundo = await CadastrarPacienteAsync(client);
        var inicio = Instalante(Local(ProximaSegunda(), 8, 0));

        var clienteUm = factory.CreateClient();
        Autenticar(clienteUm, primeiro.AccessToken);
        var clienteDois = factory.CreateClient();
        Autenticar(clienteDois, segundo.AccessToken);

        var resultados = await Task.WhenAll(
            AgendarAsync(clienteUm, profissional.UsuarioId, inicio),
            AgendarAsync(clienteDois, profissional.UsuarioId, inicio));

        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.Conflict],
            resultados.Select(r => r.StatusCode).OrderBy(s => s).ToArray());
        var perdedor = resultados.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        await VerificarErroAsync(perdedor, HttpStatusCode.Conflict, "horario-indisponivel");
        Assert.Equal(1, await ContarConsultasDoProfissionalAsync(profissional.UsuarioId));
    }

    [Fact]
    public async Task Deve_ManterUmaConfirmacaoPorDisputa_QuandoDisputasSimultaneasSeRepetirem()
    {
        // A contenção simultânea do gist pode deadlockar (40P01) em vez de cair no 23P01:
        // nesse caso o perdedor recebia 500. Repetir a disputa em grade trava a regressão —
        // toda rodada resolve em exatamente uma confirmação e um conflito tipado.
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var primeiro = await CadastrarPacienteAsync(client);
        var segundo = await CadastrarPacienteAsync(client);
        var clienteUm = factory.CreateClient();
        Autenticar(clienteUm, primeiro.AccessToken);
        var clienteDois = factory.CreateClient();
        Autenticar(clienteDois, segundo.AccessToken);

        var horarios = new[] { (8, 0), (8, 30), (9, 0), (9, 30) };
        var segundaBase = ProximaSegunda();
        for (var rodada = 0; rodada < 12; rodada++)
        {
            var segunda = segundaBase.AddDays(7 * (rodada / 4));
            var (hora, minuto) = horarios[rodada % 4];
            var inicio = Instalante(Local(segunda, hora, minuto));
            var resultados = await Task.WhenAll(
                AgendarAsync(clienteUm, profissional.UsuarioId, inicio),
                AgendarAsync(clienteDois, profissional.UsuarioId, inicio));

            Assert.Equal(
                [HttpStatusCode.Created, HttpStatusCode.Conflict],
                resultados.Select(r => r.StatusCode).OrderBy(s => s).ToArray());
        }

        Assert.Equal(12, await ContarConsultasDoProfissionalAsync(profissional.UsuarioId));
    }

    // ── sobreposição da própria agenda (AC3) ─────────────────────────────────────

    [Fact]
    public async Task Deve_ImpedirAgendamentoSobreposto_QuandoPacienteJaTemConsultaNaqueleHorario()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var outroProfissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Beatriz Lima");
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 8, 0)))).StatusCode);

        // Mesmo instante, outro profissional: a agenda do paciente é o conflito (AC3).
        var sobreposto = await AgendarAsync(
            client, outroProfissional.UsuarioId, Instalante(Local(segunda, 8, 0)));

        await VerificarErroAsync(sobreposto, HttpStatusCode.Conflict, "conflito-na-sua-agenda");
        Assert.Equal(1, await ContarConsultasDoPacienteAsync(paciente.UsuarioId));
    }

    [Fact]
    public async Task Deve_PermitirConsultaEncostada_QuandoPacienteAgendarLogoAposATerminar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();

        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 8, 0)))).StatusCode);
        // 08:30 começa exatamente quando a consulta das 08:00 termina — '[)' não conflita.
        var encostada = await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 8, 30)));

        Assert.Equal(HttpStatusCode.Created, encostada.StatusCode);
        Assert.Equal(2, await ContarConsultasDoPacienteAsync(paciente.UsuarioId));
    }

    // ── quem pode agendar (AC4) ──────────────────────────────────────────────────

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoVisitanteSemSessaoTentarAgendar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        client.DefaultRequestHeaders.Authorization = null;

        var resposta = await AgendarAsync(
            client, profissional.UsuarioId, Instalante(Local(ProximaSegunda(), 8, 0)));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Equal(0, await ContarConsultasDoProfissionalAsync(profissional.UsuarioId));
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoProfissionalTentarAgendarComoPaciente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        Autenticar(client, profissional.AccessToken);

        var resposta = await AgendarAsync(
            client, profissional.UsuarioId, Instalante(Local(ProximaSegunda(), 8, 0)));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Equal(0, await ContarConsultasDoProfissionalAsync(profissional.UsuarioId));
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoAdministradorTentarAgendarComoPaciente()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Admin:Nome"] = "Administradora Teste",
            ["Admin:Email"] = $"admin-{Guid.NewGuid():N}@exemplo.com",
            ["Admin:Senha"] = "senha-admin-123",
        };
        using var factory = new VivoraApiFactory(_postgres.ConnectionString, settings);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);

        var login = await client.PostAsync("/api/identidade/sessoes", new StringContent(
            JsonSerializer.Serialize(new { email = settings["Admin:Email"], senha = settings["Admin:Senha"] }),
            Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var payload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        Autenticar(client, payload.RootElement.GetProperty("accessToken").GetString()!);

        var resposta = await AgendarAsync(
            client, profissional.UsuarioId, Instalante(Local(ProximaSegunda(), 8, 0)));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Equal(0, await ContarConsultasDoProfissionalAsync(profissional.UsuarioId));
    }

    // ── slot válido: só o livre calculado ────────────────────────────────────────

    [Fact]
    public async Task Deve_RecusarHorarioIndisponivel_QuandoInstanteNaoForSlotDaGrade()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();

        // Dentro da faixa (08:00–10:00) mas fora da grade recortada pela duração de 30.
        var desalinhado = await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 8, 15)));
        await VerificarErroAsync(desalinhado, HttpStatusCode.Conflict, "horario-indisponivel");

        // Dia sem atendimento (terça não tem faixa na grade do helper).
        var semGrade = await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda.AddDays(1), 8, 0)));
        await VerificarErroAsync(semGrade, HttpStatusCode.Conflict, "horario-indisponivel");

        Assert.Equal(0, await ContarConsultasDoPacienteAsync(paciente.UsuarioId));
    }

    [Fact]
    public async Task Deve_RecusarHorarioIndisponivel_QuandoPeriodoEstiverBloqueado()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var segunda = ProximaSegunda();

        Autenticar(client, profissional.AccessToken);
        var bloqueio = await CriarExcecaoAsync(client, "block",
            $"{segunda:yyyy-MM-dd}T08:00:00", $"{segunda:yyyy-MM-dd}T09:00:00", null);
        Assert.Equal(HttpStatusCode.Created, bloqueio.StatusCode);

        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var resposta = await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(segunda, 8, 0)));

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "horario-indisponivel");
        Assert.Equal(0, await ContarConsultasDoPacienteAsync(paciente.UsuarioId));
    }

    [Fact]
    public async Task Deve_RecusarHorarioIndisponivel_QuandoInstanteEstiverForaDaJanelaVisivel()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);

        // Segunda passada: a grade é recorrente, mas o passado nunca é horário livre.
        var passada = ProximaSegunda().AddDays(-7);
        var noPassado = await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(passada, 8, 0)));
        await VerificarErroAsync(noPassado, HttpStatusCode.Conflict, "horario-indisponivel");

        // Além do horizonte visível (60 dias): a janela de leitura limita o agendável.
        var alemDoHorizonte = ProximaSegunda().AddDays(70);
        var futuroDistante = await AgendarAsync(client, profissional.UsuarioId, Instalante(Local(alemDoHorizonte, 8, 0)));
        await VerificarErroAsync(futuroDistante, HttpStatusCode.Conflict, "horario-indisponivel");

        Assert.Equal(0, await ContarConsultasDoPacienteAsync(paciente.UsuarioId));
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontradoUnico_QuandoProfissionalNaoPublicadoForEscolhido()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        // Pendente (nunca aprovado), mas com grade salva: preparar é permitido, agendar não.
        var pendente = await CriarProfissionalAsync(client);
        Autenticar(client, pendente.AccessToken);
        Assert.Equal(HttpStatusCode.OK,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "10:00")])).StatusCode);

        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);
        var inicio = Instalante(Local(ProximaSegunda(), 8, 0));
        var doPendente = await AgendarAsync(client, pendente.UsuarioId, inicio);
        var doInexistente = await AgendarAsync(client, Guid.NewGuid(), inicio);

        await VerificarErroAsync(doPendente, HttpStatusCode.NotFound, "perfil-nao-encontrado");
        Assert.Equal(HttpStatusCode.NotFound, doInexistente.StatusCode);
        Assert.Equal(
            await doPendente.Content.ReadAsStringAsync(),
            await doInexistente.Content.ReadAsStringAsync());
        Assert.Equal(0, await ContarConsultasDoPacienteAsync(paciente.UsuarioId));
    }

    [Fact]
    public async Task Deve_RejeitarPedidoSemInicio_QuandoCorpoForInvalido()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);

        var resposta = await client.PostAsync(
            $"/api/profissionais/{profissional.UsuarioId}/consultas",
            new StringContent("{}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(0, await ContarConsultasDoPacienteAsync(paciente.UsuarioId));
    }

    // ── helpers ──────────────────────────────────────────────────────────────────

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId);

    private sealed record PaginaHorarios(int Total, List<JsonElement> Itens);

    private static string Instalante(DateTimeOffset instante) =>
        instante.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");

    /// <summary>Segunda-feira estritamente futura no fuso do profissional (America/Sao_Paulo).</summary>
    private static DateOnly ProximaSegunda()
    {
        var hoje = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")));
        var ateSegunda = ((int)DayOfWeek.Monday - (int)hoje.DayOfWeek + 7) % 7;
        return hoje.AddDays(ateSegunda == 0 ? 7 : ateSegunda);
    }

    /// <summary>Meia-noite local (fuso -03 fixo de America/Sao_Paulo) convertida ao instante UTC.</summary>
    private static DateTimeOffset Local(DateOnly data, int hora, int minuto) =>
        new(data.ToDateTime(new TimeOnly(hora, minuto)), TimeSpan.FromHours(-3));

    private static void Autenticar(HttpClient client, string accessToken) =>
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

    private static async Task<HttpResponseMessage> AgendarAsync(
        HttpClient client, Guid professionalId, string inicioIso)
    {
        var corpo = JsonSerializer.Serialize(new { inicio = inicioIso });
        return await client.PostAsync(
            $"/api/profissionais/{professionalId}/consultas",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> SalvarGradeAsync(
        HttpClient client, int duracao, (int Dia, string Inicio, string Fim)[] faixas)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            duracaoMinutos = duracao,
            faixas = faixas.Select(f => new { diaSemana = f.Dia, inicio = f.Inicio, fim = f.Fim }),
        });
        var pedido = new HttpRequestMessage(HttpMethod.Put, MinhaDisponibilidadePath)
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
        };
        return await client.SendAsync(pedido);
    }

    private static async Task<HttpResponseMessage> CriarExcecaoAsync(
        HttpClient client, string tipo, string inicioLocal, string fimLocal, string? motivo)
    {
        var corpo = JsonSerializer.Serialize(new { tipo, inicioLocal, fimLocal, motivo });
        return await client.PostAsync(
            MinhasExcecoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<PaginaHorarios> ObterHorariosLivresAsync(
        HttpClient client, Guid professionalId, DateOnly dia)
    {
        var inicio = Instalante(Local(dia, 0, 0));
        var fim = Instalante(Local(dia.AddDays(1), 0, 0));
        var path = string.Format(HorariosLivresPathTemplate, professionalId);
        var resposta = await client.GetAsync(
            $"{path}?inicio={Uri.EscapeDataString(inicio)}&fim={Uri.EscapeDataString(fim)}");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return new PaginaHorarios(
            payload.RootElement.GetProperty("totalRegistros").GetInt32(),
            payload.RootElement.GetProperty("itens").EnumerateArray().Select(item => item.Clone()).ToList());
    }

    private static async Task VerificarErroAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string tipo)
    {
        Assert.Equal(esperado, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(tipo, payload.RootElement.GetProperty("type").GetString());
    }

    private async Task<SessaoCapturada> CriarProfissionalAsync(
        HttpClient client, string nome = "Dra. Ana Souza")
    {
        var specialtyId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var email = $"dra-{Guid.NewGuid():N}@exemplo.com";
        var corpo = JsonSerializer.Serialize(new
        {
            nome,
            email,
            senha = "senha-forte-123",
            nomeConselho = "CRM",
            registroConselho = "123456-MS",
            especialidades = new[] { specialtyId },
        });
        var resposta = await client.PostAsync(
            CadastroProfissionalPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return new SessaoCapturada(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!));
    }

    private async Task<SessaoCapturada> CriarProfissionalPublicadoComGradeAsync(
        HttpClient client, string nome = "Dra. Ana Souza")
    {
        var sessao = await CriarProfissionalAsync(client, nome);
        await AprovarCredenciamentoAsync(sessao.UsuarioId);
        await InserirLocalAsync(sessao.UsuarioId, "Campo Grande");
        Autenticar(client, sessao.AccessToken);
        Assert.Equal(HttpStatusCode.OK,
            (await SalvarGradeAsync(client, 30, [(1, "08:00", "10:00")])).StatusCode);
        return sessao;
    }

    private async Task<SessaoCapturada> CadastrarPacienteAsync(HttpClient client, string nome = "Paciente Teste")
    {
        var corpo = JsonSerializer.Serialize(new
        {
            nome,
            email = $"paciente-{Guid.NewGuid():N}@exemplo.com",
            senha = "senha-forte-123",
        });
        var cadastro = await client.PostAsync(
            CadastroPacientePath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        return new SessaoCapturada(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!));
    }

    private async Task AprovarCredenciamentoAsync(Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE professional_credentialing SET credentialing_status = 'approved' WHERE professional_id = @id",
            connection);
        command.Parameters.AddWithValue("id", professionalId);
        await command.ExecuteNonQueryAsync();
    }

    private async Task InserirLocalAsync(Guid professionalId, string city)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO professional_locations (professional_id, city) VALUES (@professional_id, @city)",
            connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("city", city);
        await command.ExecuteNonQueryAsync();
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

    private async Task<int> ContarConsultasDoPacienteAsync(Guid patientId) =>
        await ContarAsync("SELECT count(*) FROM appointments WHERE patient_id = @id", patientId);

    private async Task<int> ContarConsultasDoProfissionalAsync(Guid professionalId) =>
        await ContarAsync("SELECT count(*) FROM appointments WHERE professional_id = @id", professionalId);

    private async Task<int> ContarVinculosAsync(Guid patientId, Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM care_links WHERE patient_id = @patient_id AND professional_id = @professional_id",
            connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private async Task<int> ContarAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
}
