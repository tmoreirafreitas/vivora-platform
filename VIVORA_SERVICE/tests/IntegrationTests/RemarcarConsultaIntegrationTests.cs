using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-010 AC2/AC3/AC4/AC5 (remarcação) — mover a própria consulta para outro horário livre do
/// mesmo profissional em um único fluxo: a mesma consulta troca de intervalo na mesma operação
/// (o horário antigo volta a ficar livre e o novo é confirmado — nunca sem horário). Se o novo
/// horário foi ocupado no meio do fluxo, o 409 <c>horario-indisponivel</c> volta e a consulta
/// original permanece intacta no horário antigo; sobreposição da própria agenda é
/// <c>conflito-na-sua-agenda</c>. Passada devolve <c>consulta-no-passado</c>, já encerrada
/// <c>consulta-ja-encerrada</c>, consulta de outro paciente (ou inexistente) o mesmo 404.
/// Visitante 401 e papel profissional 403.
/// </summary>
[Collection("vivora-api")]
public sealed class RemarcarConsultaIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    private const string MinhaAgendaPath = "/api/profissionais/minha-agenda";
    private const string MinhasConsultasPath = "/api/pacientes/minhas-consultas";

    private readonly VivoraPostgresFixture _postgres;

    public RemarcarConsultaIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_RemarcarConsulta_QuandoPacienteEscolheOutroHorarioLivreDoMesmoProfissional()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var segunda = ProximaSegunda();
        var consultaId = await AgendarComoAsync(client, paciente, profissional.UsuarioId, Local(segunda, 8, 0));

        Autenticar(client, paciente.AccessToken);
        var resposta = await RemarcarAsync(client, consultaId, Local(segunda, 9, 0));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(consultaId, payload.RootElement.GetProperty("id").GetGuid());
        Assert.Equal(profissional.UsuarioId, payload.RootElement.GetProperty("profissionalId").GetGuid());
        Assert.Equal(Local(segunda, 9, 0), payload.RootElement.GetProperty("inicio").GetDateTimeOffset());
        Assert.Equal(Local(segunda, 9, 30), payload.RootElement.GetProperty("fim").GetDateTimeOffset());
        Assert.Equal("scheduled", payload.RootElement.GetProperty("status").GetString());

        var (inicio, fim, duracao, status, _) = await ConsultarConsultaAsync(consultaId);
        Assert.Equal(Local(segunda, 9, 0), inicio);
        Assert.Equal(Local(segunda, 9, 30), fim);
        Assert.Equal(30, duracao);
        Assert.Equal("scheduled", status);

        var anonimo = factory.CreateClient();
        var livres = JsonDocument.Parse(await (await anonimo.GetAsync(
            $"/api/profissionais/{profissional.UsuarioId}/horarios-livres?pagina=1&tamanhoPagina=100"))
            .Content.ReadAsStringAsync()).RootElement;
        var livreInicios = livres.GetProperty("itens").EnumerateArray()
            .Select(item => item.GetProperty("inicio").GetDateTimeOffset()).ToList();
        Assert.Contains(Local(segunda, 8, 0), livreInicios);
        Assert.DoesNotContain(Local(segunda, 9, 0), livreInicios);

        Autenticar(client, profissional.AccessToken);
        var agenda = JsonDocument.Parse(await (await client.GetAsync(
            $"{MinhaAgendaPath}?pagina=1&tamanhoPagina=10")).Content.ReadAsStringAsync()).RootElement;
        var item = agenda.GetProperty("itens").EnumerateArray()
            .Single(i => i.GetProperty("id").GetGuid() == consultaId);
        Assert.Equal(Local(segunda, 9, 0), item.GetProperty("inicio").GetDateTimeOffset());
        Assert.Equal("scheduled", item.GetProperty("status").GetString());

        Autenticar(client, paciente.AccessToken);
        var minhas = JsonDocument.Parse(await (await client.GetAsync(
            $"{MinhasConsultasPath}?pagina=1&tamanhoPagina=10")).Content.ReadAsStringAsync()).RootElement;
        var minha = minhas.GetProperty("itens").EnumerateArray()
            .Single(i => i.GetProperty("id").GetGuid() == consultaId);
        Assert.Equal(Local(segunda, 9, 0), minha.GetProperty("inicio").GetDateTimeOffset());
    }

    [Fact]
    public async Task Deve_ManterConsultaOriginal_QuandoNovoHorarioFoiOcupadoPorOutroPaciente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var outroPaciente = await CadastrarPacienteAsync(client);
        var segunda = ProximaSegunda();
        var consultaId = await AgendarComoAsync(client, paciente, profissional.UsuarioId, Local(segunda, 8, 0));
        await AgendarComoAsync(client, outroPaciente, profissional.UsuarioId, Local(segunda, 9, 0));

        Autenticar(client, paciente.AccessToken);
        var resposta = await RemarcarAsync(client, consultaId, Local(segunda, 9, 0));

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "horario-indisponivel");
        var (inicio, _, _, status, canceladaPor) = await ConsultarConsultaAsync(consultaId);
        Assert.Equal(Local(segunda, 8, 0), inicio);
        Assert.Equal("scheduled", status);
        Assert.Null(canceladaPor);
    }

    [Fact]
    public async Task Deve_ManterApenasUmVencedor_QuandoRemarcacaoDisputaComAgendamentoSimultaneo()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var concorrente = await CadastrarPacienteAsync(client);
        var segunda = ProximaSegunda();
        var consultaId = await AgendarComoAsync(client, paciente, profissional.UsuarioId, Local(segunda, 8, 0));
        var alvo = Local(segunda, 9, 0);

        var clienteRemarca = factory.CreateClient();
        Autenticar(clienteRemarca, paciente.AccessToken);
        var clienteAgenda = factory.CreateClient();
        Autenticar(clienteAgenda, concorrente.AccessToken);

        var resultados = await Task.WhenAll(
            RemarcarAsync(clienteRemarca, consultaId, alvo),
            AgendarAsync(clienteAgenda, profissional.UsuarioId, alvo));

        // Exatamente um vencedor (remarcar 200 ou agendar 201) e um perdedor em conflito.
        Assert.Equal(1, resultados.Count(r =>
            r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created));
        Assert.Equal(1, resultados.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        var perdedor = resultados.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        await VerificarErroAsync(perdedor, HttpStatusCode.Conflict, "horario-indisponivel");

        Assert.Equal(1, await ContarAgendadasDoProfissionalEmAsync(profissional.UsuarioId, alvo));
        var (inicio, _, _, status, _) = await ConsultarConsultaAsync(consultaId);
        Assert.Equal("scheduled", status);
        if (resultados[0].StatusCode == HttpStatusCode.OK)
        {
            // Remarcação venceu: a consulta moveu e o horário antigo foi liberado.
            Assert.Equal(alvo, inicio);
            Assert.Equal(0, await ContarAgendadasDoProfissionalEmAsync(profissional.UsuarioId, Local(segunda, 8, 0)));
        }
        else
        {
            // Agendamento venceu: a original permanece intacta no horário antigo.
            Assert.Equal(Local(segunda, 8, 0), inicio);
        }
    }

    [Fact]
    public async Task Deve_ManterConsultaOriginal_QuandoRemarcacaoColideComASuaAgenda()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var outroProfissional = await CriarProfissionalPublicadoComGradeAsync(client, "Dra. Beatriz Lima");
        var paciente = await CadastrarPacienteAsync(client);
        var segunda = ProximaSegunda();
        var consultaId = await AgendarComoAsync(client, paciente, profissional.UsuarioId, Local(segunda, 8, 0));
        await AgendarComoAsync(client, paciente, outroProfissional.UsuarioId, Local(segunda, 9, 0));

        Autenticar(client, paciente.AccessToken);
        var resposta = await RemarcarAsync(client, consultaId, Local(segunda, 9, 0));

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "conflito-na-sua-agenda");
        var (inicio, _, _, status, _) = await ConsultarConsultaAsync(consultaId);
        Assert.Equal(Local(segunda, 8, 0), inicio);
        Assert.Equal("scheduled", status);
    }

    [Fact]
    public async Task Deve_RejeitarRemarcacao_QuandoDestinoNaoEhHorarioLivre()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var segunda = ProximaSegunda();
        var consultaId = await AgendarComoAsync(client, paciente, profissional.UsuarioId, Local(segunda, 8, 0));

        Autenticar(client, paciente.AccessToken);
        // 11:00 está fora da grade (08:00–10:00) — não é horário livre.
        var resposta = await RemarcarAsync(client, consultaId, Local(segunda, 11, 0));

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "horario-indisponivel");
        var (inicio, _, _, status, _) = await ConsultarConsultaAsync(consultaId);
        Assert.Equal(Local(segunda, 8, 0), inicio);
        Assert.Equal("scheduled", status);
    }

    [Fact]
    public async Task Deve_RejeitarRemarcacao_QuandoConsultaJaPassou()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await InserirConsultaPassadaAsync(paciente.UsuarioId, profissional.UsuarioId);

        Autenticar(client, paciente.AccessToken);
        var resposta = await RemarcarAsync(client, consultaId, Local(ProximaSegunda(), 9, 0));

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "consulta-no-passado");
        var (_, _, _, status, canceladaPor) = await ConsultarConsultaAsync(consultaId);
        Assert.Equal("scheduled", status);
        Assert.Null(canceladaPor);
    }

    [Fact]
    public async Task Deve_RejeitarRemarcacao_QuandoConsultaJaEstiverCancelada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await AgendarComoAsync(
            client, paciente, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));
        Autenticar(client, paciente.AccessToken);
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsync($"{MinhasConsultasPath}/{consultaId}/cancelar", null)).StatusCode);

        var resposta = await RemarcarAsync(client, consultaId, Local(ProximaSegunda(), 9, 0));

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "consulta-ja-encerrada");
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrada_QuandoOutroPacienteTentaRemarcar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await AgendarComoAsync(
            client, paciente, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));
        var outroPaciente = await CadastrarPacienteAsync(client);
        Autenticar(client, outroPaciente.AccessToken);

        var resposta = await RemarcarAsync(client, consultaId, Local(ProximaSegunda(), 9, 0));

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "consulta-nao-encontrada");
        var (inicio, _, _, status, _) = await ConsultarConsultaAsync(consultaId);
        Assert.Equal(Local(ProximaSegunda(), 8, 0), inicio);
        Assert.Equal("scheduled", status);
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrada_QuandoConsultaNaoExiste()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);

        var resposta = await RemarcarAsync(
            client, Guid.CreateVersion7(), Local(ProximaSegunda(), 9, 0));

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "consulta-nao-encontrada");
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoVisitanteTentaRemarcar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await RemarcarAsync(
            client, Guid.CreateVersion7(), Local(ProximaSegunda(), 9, 0));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoProfissionalTentaRemarcarPelaListaDoPaciente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await AgendarComoAsync(
            client, paciente, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));
        Autenticar(client, profissional.AccessToken);

        var resposta = await RemarcarAsync(client, consultaId, Local(ProximaSegunda(), 9, 0));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        var (inicio, _, _, status, _) = await ConsultarConsultaAsync(consultaId);
        Assert.Equal(Local(ProximaSegunda(), 8, 0), inicio);
        Assert.Equal("scheduled", status);
    }

    // ── helpers ────────────────────────────────────────────────────────────────────

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId);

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
        HttpClient client, Guid professionalId, DateTimeOffset inicio)
    {
        var corpo = JsonSerializer.Serialize(new { inicio = Instalante(inicio) });
        return await client.PostAsync(
            $"/api/profissionais/{professionalId}/consultas",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> RemarcarAsync(
        HttpClient client, Guid consultaId, DateTimeOffset novoInicio)
    {
        var corpo = JsonSerializer.Serialize(new { inicio = Instalante(novoInicio) });
        return await client.PostAsync(
            $"{MinhasConsultasPath}/{consultaId}/remarcar",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private async Task<Guid> AgendarComoAsync(
        HttpClient client, SessaoCapturada paciente, Guid professionalId, DateTimeOffset inicio)
    {
        Autenticar(client, paciente.AccessToken);
        var resposta = await AgendarAsync(client, professionalId, inicio);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task VerificarErroAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string tipo)
    {
        Assert.Equal(esperado, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(tipo, payload.RootElement.GetProperty("type").GetString());
    }

    private async Task<(DateTimeOffset Inicio, DateTimeOffset Fim, int Duracao, string Status, Guid? CanceladaPor)>
        ConsultarConsultaAsync(Guid consultaId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT starts_at, ends_at, duration_minutes, status, cancelled_by_user_id
            FROM appointments WHERE id = @id
            """, connection);
        command.Parameters.AddWithValue("id", consultaId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (
            reader.GetFieldValue<DateTimeOffset>(0),
            reader.GetFieldValue<DateTimeOffset>(1),
            reader.GetInt32(2),
            reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetGuid(4));
    }

    private async Task<int> ContarAgendadasDoProfissionalEmAsync(Guid professionalId, DateTimeOffset inicio)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT COUNT(*) FROM appointments
            WHERE professional_id = @professional_id AND status = 'scheduled' AND starts_at = @inicio
            """, connection);
        command.Parameters.AddWithValue("professional_id", professionalId);
        command.Parameters.AddWithValue("inicio", inicio.ToUniversalTime());
        var total = await command.ExecuteScalarAsync();
        return Convert.ToInt32(total);
    }

    private async Task<Guid> InserirConsultaPassadaAsync(Guid patientId, Guid professionalId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO appointments
                (patient_id, professional_id, starts_at, ends_at, duration_minutes, status)
            VALUES (@patient_id, @professional_id,
                    '2026-01-12T11:00:00Z'::timestamptz, '2026-01-12T11:30:00Z'::timestamptz,
                    30, 'scheduled')
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("patient_id", patientId);
        command.Parameters.AddWithValue("professional_id", professionalId);
        var id = await command.ExecuteScalarAsync();
        Assert.NotNull(id);
        return (Guid)id!;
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

    private async Task<SessaoCapturada> CriarProfissionalAsync(HttpClient client, string nome = "Dra. Ana Souza")
    {
        var specialtyId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            nome,
            email = $"dra-{Guid.NewGuid():N}@exemplo.com",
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

    private async Task<SessaoCapturada> CadastrarPacienteAsync(HttpClient client)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Paciente Teste",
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
}
