using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-010 AC1/AC4/AC5 (lado paciente) — cancelar a própria consulta: só o paciente dono cancela
/// consulta agendada futura; ela fica cancelada com o paciente como autor e o horário volta a
/// ficar livre, e o profissional vê a cancelada na própria agenda. Passada devolve o 409
/// <c>consulta-no-passado</c>; já encerrada, <c>consulta-ja-encerrada</c>; consulta de outro
/// paciente (ou inexistente), o mesmo 404 — sem revelar existência. Visitante 401 e papel
/// profissional 403 (cancelar pela agenda é HU-009).
/// </summary>
[Collection("vivora-api")]
public sealed class CancelarConsultaPeloPacienteIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    private const string MinhaAgendaPath = "/api/profissionais/minha-agenda";
    private const string MinhasConsultasPath = "/api/pacientes/minhas-consultas";

    private readonly VivoraPostgresFixture _postgres;

    public CancelarConsultaPeloPacienteIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_CancelarConsultaFutura_QuandoPacienteCancelaESlotVoltaLivreEProfissionalVeCancelada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var segunda = ProximaSegunda();
        var consultaId = await AgendarComoAsync(client, paciente, profissional.UsuarioId, Local(segunda, 8, 0));

        Autenticar(client, paciente.AccessToken);
        var resposta = await client.PostAsync($"{MinhasConsultasPath}/{consultaId}/cancelar", null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(consultaId, payload.RootElement.GetProperty("id").GetGuid());
        Assert.Equal("cancelled", payload.RootElement.GetProperty("status").GetString());

        var (status, canceladaPor, canceladaEm) = await ConsultarCancelamentoAsync(consultaId);
        Assert.Equal("cancelled", status);
        Assert.Equal(paciente.UsuarioId, canceladaPor);
        Assert.NotNull(canceladaEm);

        var anonimo = factory.CreateClient();
        var livres = JsonDocument.Parse(await (await anonimo.GetAsync(
            $"/api/profissionais/{profissional.UsuarioId}/horarios-livres?pagina=1&tamanhoPagina=100"))
            .Content.ReadAsStringAsync()).RootElement;
        Assert.Contains(
            livres.GetProperty("itens").EnumerateArray(),
            item => item.GetProperty("inicio").GetDateTimeOffset() == Local(segunda, 8, 0));

        Autenticar(client, profissional.AccessToken);
        var agenda = JsonDocument.Parse(await (await client.GetAsync(
            $"{MinhaAgendaPath}?pagina=1&tamanhoPagina=10")).Content.ReadAsStringAsync()).RootElement;
        var item = agenda.GetProperty("itens").EnumerateArray()
            .Single(i => i.GetProperty("id").GetGuid() == consultaId);
        Assert.Equal("cancelled", item.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Deve_RejeitarCancelamentoPeloPaciente_QuandoConsultaJaEstiverCancelada()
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

        var resposta = await client.PostAsync($"{MinhasConsultasPath}/{consultaId}/cancelar", null);

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "consulta-ja-encerrada");
    }

    [Fact]
    public async Task Deve_RejeitarCancelamentoPeloPaciente_QuandoConsultaJaPassou()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await InserirConsultaPassadaAsync(paciente.UsuarioId, profissional.UsuarioId);
        Autenticar(client, paciente.AccessToken);

        var resposta = await client.PostAsync($"{MinhasConsultasPath}/{consultaId}/cancelar", null);

        await VerificarErroAsync(resposta, HttpStatusCode.Conflict, "consulta-no-passado");
        var (status, canceladaPor, _) = await ConsultarCancelamentoAsync(consultaId);
        Assert.Equal("scheduled", status);
        Assert.Null(canceladaPor);
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrada_QuandoOutroPacienteTentaCancelar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await AgendarComoAsync(
            client, paciente, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));
        var outroPaciente = await CadastrarPacienteAsync(client);
        Autenticar(client, outroPaciente.AccessToken);

        var resposta = await client.PostAsync($"{MinhasConsultasPath}/{consultaId}/cancelar", null);

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "consulta-nao-encontrada");
        var (status, canceladaPor, _) = await ConsultarCancelamentoAsync(consultaId);
        Assert.Equal("scheduled", status);
        Assert.Null(canceladaPor);
    }

    [Fact]
    public async Task Deve_RetornarNaoEncontrada_QuandoConsultaNaoExiste()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var paciente = await CadastrarPacienteAsync(client);
        Autenticar(client, paciente.AccessToken);

        var resposta = await client.PostAsync(
            $"{MinhasConsultasPath}/{Guid.CreateVersion7()}/cancelar", null);

        await VerificarErroAsync(resposta, HttpStatusCode.NotFound, "consulta-nao-encontrada");
    }

    [Fact]
    public async Task Deve_RetornarNaoAutorizado_QuandoVisitanteTentaCancelar()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await client.PostAsync(
            $"{MinhasConsultasPath}/{Guid.CreateVersion7()}/cancelar", null);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_RetornarProibido_QuandoProfissionalTentaCancelarPelaListaDoPaciente()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client);
        var consultaId = await AgendarComoAsync(
            client, paciente, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));
        Autenticar(client, profissional.AccessToken);

        var resposta = await client.PostAsync($"{MinhasConsultasPath}/{consultaId}/cancelar", null);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        var (status, _, _) = await ConsultarCancelamentoAsync(consultaId);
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

    private async Task<Guid> AgendarComoAsync(
        HttpClient client, SessaoCapturada paciente, Guid professionalId, DateTimeOffset inicio)
    {
        Autenticar(client, paciente.AccessToken);
        var corpo = JsonSerializer.Serialize(new { inicio = Instalante(inicio) });
        var resposta = await client.PostAsync(
            $"/api/profissionais/{professionalId}/consultas",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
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

    private async Task<(string Status, Guid? CanceladaPor, DateTimeOffset? CanceladaEm)> ConsultarCancelamentoAsync(Guid consultaId)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT status, cancelled_by_user_id, cancelled_at FROM appointments WHERE id = @id",
            connection);
        command.Parameters.AddWithValue("id", consultaId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (
            reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetGuid(1),
            reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2));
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

    private async Task<SessaoCapturada> CriarProfissionalAsync(HttpClient client)
    {
        var specialtyId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Dra. Ana Souza",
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

    private async Task<SessaoCapturada> CriarProfissionalPublicadoComGradeAsync(HttpClient client)
    {
        var sessao = await CriarProfissionalAsync(client);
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
