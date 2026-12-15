using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-011 — comunicações de agendamento na borda HTTP: agendar cria, na MESMA transação, a
/// confirmação (inbox + e-mail) para paciente e profissional e o lembrete pré-criado dos dois
/// lados com vencimento 24h antes (AC1/AC2 — o disparo pelo worker tem suíte própria); cancelar
/// e remarcar avisam o outro lado e re-marcam/removem o lembrete (AC2/AC3). As asserções leem a
/// tabela <c>notifications</c> por SQL puro.
/// </summary>
[Collection("vivora-api")]
public sealed class ComunicacoesAgendamentoIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";

    private readonly VivoraPostgresFixture _postgres;

    public ComunicacoesAgendamentoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    // ── agendar (AC1 + lembrete pré-criado) ──────────────────────────────────────

    [Fact]
    public async Task Deve_CriarConfirmacaoELembreteParaAmbos_QuandoConsultaForAgendada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);
        var inicio = Local(ProximaSegunda(), 8, 0);

        var consultaId = await AgendarEObterIdAsync(client, profissional.UsuarioId, inicio);

        // Confirmação nos dois canais para os dois lados (AC1).
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_created", "inbox", paciente.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_created", "email", paciente.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_created", "inbox", profissional.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_created", "email", profissional.UsuarioId));

        // Lembrete pré-criado dos dois lados, vencendo 24h antes do início (AC2).
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "inbox", paciente.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "email", paciente.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "inbox", profissional.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "email", profissional.UsuarioId));
        Assert.Equal(inicio.AddHours(-24), await LerVencimentoLembreteAsync(consultaId, paciente.UsuarioId));

        // Estados de nascimento: inbox já entregue na central; e-mail pendente para o worker.
        Assert.Equal("sent", await LerCampoNotificacaoAsync(consultaId, "appointment_created", "inbox", paciente.UsuarioId, "delivery_status"));
        Assert.Equal("pending", await LerCampoNotificacaoAsync(consultaId, "appointment_created", "email", paciente.UsuarioId, "delivery_status"));

        // Snapshot legível para cada lado, com a outra parte e o horário no fuso do profissional.
        var corpoPaciente = await LerCampoNotificacaoAsync(consultaId, "appointment_created", "inbox", paciente.UsuarioId, "body");
        Assert.Contains("Dra. Ana Souza", corpoPaciente);
        Assert.Contains("08:00", corpoPaciente);
        var corpoProfissional = await LerCampoNotificacaoAsync(consultaId, "appointment_created", "inbox", profissional.UsuarioId, "body");
        Assert.Contains("Paciente Teste", corpoProfissional);
    }

    [Fact]
    public async Task Deve_NaoCriarNotificacao_QuandoAgendamentoForPerdidoNaDisputa()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var vencedor = await CadastrarPacienteAsync(client, "Paciente Vencedor");
        var perdedor = await CadastrarPacienteAsync(client, "Paciente Perdedor");
        var inicio = Instalante(Local(ProximaSegunda(), 8, 0));

        Autenticar(client, vencedor.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, inicio)).StatusCode);
        Autenticar(client, perdedor.AccessToken);
        Assert.Equal(HttpStatusCode.Conflict,
            (await AgendarAsync(client, profissional.UsuarioId, inicio)).StatusCode);

        // Só o vencedor comunica: 4 linhas para ele (confirmação+lembrete × inbox+e-mail),
        // 4 para o profissional — e nenhuma para o perdedor: a transação perdida faz rollback inteiro.
        Assert.Equal(4, await ContarNotificacoesDoDestinatarioAsync(vencedor.UsuarioId));
        Assert.Equal(4, await ContarNotificacoesDoDestinatarioAsync(profissional.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesDoDestinatarioAsync(perdedor.UsuarioId));
    }

    // ── cancelar (AC3) ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Deve_AvisarPacienteERemoverLembretes_QuandoProfissionalCancelarConsulta()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);
        var consultaId = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));

        Autenticar(client, profissional.AccessToken);
        var resposta = await CancelarPeloProfissionalAsync(client, consultaId);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        // O outro lado é avisado nos dois canais; quem cancelou não recebe.
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_cancelled", "inbox", paciente.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_cancelled", "email", paciente.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_cancelled", "inbox", profissional.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_cancelled", "email", profissional.UsuarioId));

        // Lembrete pendente some dos dois lados (nunca dispara para consulta cancelada);
        // a confirmação fica como histórico do que aconteceu.
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "inbox", paciente.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "email", profissional.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_created", "inbox", paciente.UsuarioId));
    }

    [Fact]
    public async Task Deve_AvisarProfissionalERemoverLembretes_QuandoPacienteCancelarConsulta()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);
        var consultaId = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));

        var resposta = await CancelarPeloPacienteAsync(client, consultaId);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_cancelled", "inbox", profissional.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_cancelled", "email", profissional.UsuarioId));
        var corpo = await LerCampoNotificacaoAsync(consultaId, "appointment_cancelled", "inbox", profissional.UsuarioId, "body");
        Assert.Contains("Paciente Teste", corpo);
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_cancelled", "inbox", paciente.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "email", paciente.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "email", profissional.UsuarioId));
    }

    [Fact]
    public async Task Deve_RemoverLembretesPendentes_QuandoConsultaForMarcadaRealizada()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);
        var consultaId = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(ProximaSegunda(), 8, 0));

        Autenticar(client, profissional.AccessToken);
        var resposta = await MarcarRealizadaAsync(client, consultaId);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        // Consulta realizada não recebe lembrete futuro; nenhum aviso de cancelamento nasce.
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "email", paciente.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "inbox", profissional.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_cancelled", "inbox", paciente.UsuarioId));
    }

    // ── remarcar (aviso + lembrete re-marcado) ───────────────────────────────────

    [Fact]
    public async Task Deve_AvisarAmbosERemarcarLembrete_QuandoPacienteRemarcarConsulta()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();
        var consultaId = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(segunda, 8, 0));

        var resposta = await RemarcarAsync(client, consultaId, Local(segunda, 9, 0));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_rescheduled", "inbox", paciente.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_rescheduled", "email", paciente.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_rescheduled", "inbox", profissional.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_rescheduled", "email", profissional.UsuarioId));

        // O lembrete existente é re-marcado (não duplica) para o novo horário − 24h.
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "email", paciente.UsuarioId));
        Assert.Equal(Local(segunda, 9, 0).AddHours(-24), await LerVencimentoLembreteAsync(consultaId, paciente.UsuarioId));
        var corpoLembrete = await LerCampoNotificacaoAsync(consultaId, "appointment_reminder", "inbox", paciente.UsuarioId, "body");
        Assert.Contains("09:00", corpoLembrete);
    }

    [Fact]
    public async Task Deve_ManterLembreteEAvisoAusente_QuandoRemarcacaoFalharPorDisputa()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        var outro = await CadastrarPacienteAsync(client, "Paciente Ocupante");
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();
        var consultaId = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(segunda, 8, 0));

        Autenticar(client, outro.AccessToken);
        _ = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(segunda, 9, 0));

        Autenticar(client, paciente.AccessToken);
        var resposta = await RemarcarAsync(client, consultaId, Local(segunda, 9, 0));
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);

        // Rollback inteiro: lembrete segue no vencimento original e nenhum aviso nasceu.
        Assert.Equal(Local(segunda, 8, 0).AddHours(-24), await LerVencimentoLembreteAsync(consultaId, paciente.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_rescheduled", "inbox", paciente.UsuarioId));
        Assert.Equal(0, await ContarNotificacoesAsync(consultaId, "appointment_rescheduled", "email", profissional.UsuarioId));
    }

    [Fact]
    public async Task Deve_AtualizarAvisoSemDuplicar_QuandoConsultaForRemarcadaDuasVezes()
    {
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste");
        Autenticar(client, paciente.AccessToken);
        var segunda = ProximaSegunda();
        var consultaId = await AgendarEObterIdAsync(client, profissional.UsuarioId, Local(segunda, 8, 0));

        Assert.Equal(HttpStatusCode.OK, (await RemarcarAsync(client, consultaId, Local(segunda, 8, 30))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RemarcarAsync(client, consultaId, Local(segunda, 9, 0))).StatusCode);

        // Um aviso por destinatário-canal (ux do DER §4.1): o segundo ato atualiza o snapshot.
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_rescheduled", "inbox", paciente.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_rescheduled", "email", profissional.UsuarioId));
        Assert.Equal(1, await ContarNotificacoesAsync(consultaId, "appointment_reminder", "email", paciente.UsuarioId));
        var corpo = await LerCampoNotificacaoAsync(consultaId, "appointment_rescheduled", "inbox", profissional.UsuarioId, "body");
        Assert.Contains("09:00", corpo);
    }

    // ── helpers ──────────────────────────────────────────────────────────────────

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId);

    private static string Instalante(DateTimeOffset instante) =>
        instante.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");

    private static DateOnly ProximaSegunda()
    {
        var hoje = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")));
        var ateSegunda = ((int)DayOfWeek.Monday - (int)hoje.DayOfWeek + 7) % 7;
        return hoje.AddDays(ateSegunda == 0 ? 7 : ateSegunda);
    }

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

    private static async Task<HttpResponseMessage> CancelarPeloProfissionalAsync(HttpClient client, Guid consultaId) =>
        await client.PostAsync(
            $"/api/profissionais/minha-agenda/{consultaId}/cancelar",
            new StringContent("", Encoding.UTF8, "application/json"));

    private static async Task<HttpResponseMessage> CancelarPeloPacienteAsync(HttpClient client, Guid consultaId) =>
        await client.PostAsync(
            $"/api/pacientes/minhas-consultas/{consultaId}/cancelar",
            new StringContent("", Encoding.UTF8, "application/json"));

    private static async Task<HttpResponseMessage> MarcarRealizadaAsync(HttpClient client, Guid consultaId) =>
        await client.PostAsync(
            $"/api/profissionais/minha-agenda/{consultaId}/marcar-realizada",
            new StringContent("", Encoding.UTF8, "application/json"));

    private static async Task<HttpResponseMessage> RemarcarAsync(
        HttpClient client, Guid consultaId, DateTimeOffset novoInicio)
    {
        var corpo = JsonSerializer.Serialize(new { inicio = Instalante(novoInicio) });
        return await client.PostAsync(
            $"/api/pacientes/minhas-consultas/{consultaId}/remarcar",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private async Task<Guid> AgendarEObterIdAsync(HttpClient client, Guid professionalId, DateTimeOffset inicio)
    {
        var resposta = await AgendarAsync(client, professionalId, Instalante(inicio));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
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

    private static async Task<SessaoCapturada> CadastrarPacienteAsync(HttpClient client, string nome)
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

    private async Task<int> ContarNotificacoesAsync(
        Guid consultaId, string evento, string canal, Guid destinatario)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT count(*) FROM notifications
            WHERE appointment_id = @consulta AND event = @evento
              AND channel = @canal AND recipient_user_id = @destinatario
            """, connection);
        command.Parameters.AddWithValue("consulta", consultaId);
        command.Parameters.AddWithValue("evento", evento);
        command.Parameters.AddWithValue("canal", canal);
        command.Parameters.AddWithValue("destinatario", destinatario);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private async Task<int> ContarNotificacoesDoDestinatarioAsync(Guid destinatario)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM notifications WHERE recipient_user_id = @destinatario", connection);
        command.Parameters.AddWithValue("destinatario", destinatario);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private async Task<DateTimeOffset> LerVencimentoLembreteAsync(Guid consultaId, Guid destinatario)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT scheduled_for FROM notifications
            WHERE appointment_id = @consulta AND event = 'appointment_reminder'
              AND channel = 'email' AND recipient_user_id = @destinatario
            """, connection);
        command.Parameters.AddWithValue("consulta", consultaId);
        command.Parameters.AddWithValue("destinatario", destinatario);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return reader.GetFieldValue<DateTimeOffset>(0);
    }

    private async Task<string> LerCampoNotificacaoAsync(
        Guid consultaId, string evento, string canal, Guid destinatario, string coluna)
    {
        // coluna é literal dos testes (delivery_status/body) — nunca entrada externa.
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"""
            SELECT {coluna} FROM notifications
            WHERE appointment_id = @consulta AND event = @evento
              AND channel = @canal AND recipient_user_id = @destinatario
            """, connection);
        command.Parameters.AddWithValue("consulta", consultaId);
        command.Parameters.AddWithValue("evento", evento);
        command.Parameters.AddWithValue("canal", canal);
        command.Parameters.AddWithValue("destinatario", destinatario);
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? string.Empty;
    }
}
