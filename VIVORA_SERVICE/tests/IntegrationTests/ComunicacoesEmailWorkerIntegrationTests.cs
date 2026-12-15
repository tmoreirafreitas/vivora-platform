using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Vivora.Application.Notifications.UseCases;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-011 pelo canal de e-mail (ADR-0009): o worker entrega a confirmação do agendamento a partir
/// do snapshot gravado (outra parte + horário no fuso do profissional + link da página do
/// destinatário) e dispara o lembrete quando o vencimento de 24h chega — paciente e profissional,
/// sem reenvio em rodada repetida. Relógio fake e IEmailSender substituto (SEG-T02), como no
/// worker de recuperação.
/// </summary>
[Collection("vivora-api")]
public sealed class ComunicacoesEmailWorkerIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";

    private readonly VivoraPostgresFixture _postgres;

    public ComunicacoesEmailWorkerIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_EntregarConfirmacaoComLinkDoDestinatario_QuandoWorkerRolerAposAgendamento()
    {
        var emailPaciente = $"comunicacao-paciente-{Guid.NewGuid():N}@exemplo.com";
        var emailProfissional = $"comunicacao-dra-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        using var factory = NovoHost(relogio);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, emailProfissional);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste", emailPaciente);
        Autenticar(client, paciente.AccessToken);
        var inicio = Local(ProximaSegunda(), 8, 0);
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, inicio)).StatusCode);

        await ExecutarWorkerAsync(factory, relogio, paciente.UsuarioId);

        var confirmacao = Assert.Single(RecordingEmailSender.Enviadas, m => m.Para == emailPaciente);
        Assert.Contains("Consulta confirmada", confirmacao.Assunto);
        Assert.Contains("Dra. Ana Souza", confirmacao.Texto);
        Assert.Contains("08:00", confirmacao.Texto);
        Assert.Equal("https://vivora.teste/minha-conta/consultas", confirmacao.Link);

        // O lembrete ainda não venceu: nada dele; e rodada repetida não reenvia a confirmação.
        Assert.DoesNotContain(RecordingEmailSender.Enviadas,
            m => m.Para == emailPaciente && m.Assunto.Contains("Lembrete"));
        await ExecutarWorkerAsync(factory, relogio, paciente.UsuarioId);
        Assert.Single(RecordingEmailSender.Enviadas, m => m.Para == emailPaciente);
    }

    [Fact]
    public async Task Deve_EntregarLembreteParaAmbos_QuandoVencimentoDe24hChegar()
    {
        var emailPaciente = $"lembrete-paciente-{Guid.NewGuid():N}@exemplo.com";
        var emailProfissional = $"lembrete-dra-{Guid.NewGuid():N}@exemplo.com";
        var relogio = new RelogioFake(DateTimeOffset.UtcNow);
        using var factory = NovoHost(relogio);
        var client = factory.CreateClient();
        var profissional = await CriarProfissionalPublicadoComGradeAsync(client, emailProfissional);
        var paciente = await CadastrarPacienteAsync(client, "Paciente Teste", emailPaciente);
        Autenticar(client, paciente.AccessToken);
        var inicio = Local(ProximaSegunda(), 8, 0);
        Assert.Equal(HttpStatusCode.Created,
            (await AgendarAsync(client, profissional.UsuarioId, inicio)).StatusCode);

        var ateOVencimento = inicio.AddHours(-24) - relogio.GetUtcNow();
        relogio.Avancar(ateOVencimento);

        await ExecutarWorkerAsync(factory, relogio, paciente.UsuarioId);
        await ExecutarWorkerAsync(factory, relogio, profissional.UsuarioId);

        var lembretePaciente = Assert.Single(RecordingEmailSender.Enviadas,
            m => m.Para == emailPaciente && m.Assunto.Contains("Lembrete"));
        Assert.Contains("Dra. Ana Souza", lembretePaciente.Texto);
        Assert.Equal("https://vivora.teste/minha-conta/consultas", lembretePaciente.Link);

        var lembreteProfissional = Assert.Single(RecordingEmailSender.Enviadas,
            m => m.Para == emailProfissional && m.Assunto.Contains("Lembrete"));
        Assert.Contains("Paciente Teste", lembreteProfissional.Texto);
        Assert.Equal("https://vivora.teste/minha-conta/agenda", lembreteProfissional.Link);
    }

    // ── montagem ─────────────────────────────────────────────────────────────────

    private VivoraApiFactory NovoHost(RelogioFake relogio) => new(
        _postgres.ConnectionString,
        settings: new Dictionary<string, string?>
        {
            ["Email:ClientBaseUrl"] = "https://vivora.teste",
            ["Email:MaxAttempts"] = "5",
            ["Email:BackoffMinutes"] = "1,5,15,60",
        },
        configureTestServices: servicos =>
        {
            servicos.AddSingleton<TimeProvider>(relogio);
            servicos.AddSingleton<Vivora.Application.Notifications.Email.IEmailSender>(
                sp => new RecordingEmailSender());
        });

    private static async Task ExecutarWorkerAsync(
        VivoraApiFactory factory, RelogioFake relogio, Guid destinatario)
    {
        using var escopo = factory.Services.CreateScope();
        var casoDeUso = escopo.ServiceProvider.GetRequiredService<EntregarEmailsPendentes>();
        var resultado = await casoDeUso.ExecutarAsync(
            destinatario, agora: relogio.GetUtcNow(), limiteDeLote: 50, CancellationToken.None);
        Assert.True(resultado.IsSuccess, $"worker falhou: {string.Join("; ", resultado.Errors.Select(e => e.Code))}");
    }

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId, string Email);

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
        HttpClient client, Guid professionalId, DateTimeOffset inicio)
    {
        var corpo = JsonSerializer.Serialize(new { inicio = Instalante(inicio) });
        return await client.PostAsync(
            $"/api/profissionais/{professionalId}/consultas",
            new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private async Task<SessaoCapturada> CriarProfissionalPublicadoComGradeAsync(HttpClient client, string email)
    {
        var specialtyId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var corpo = JsonSerializer.Serialize(new
        {
            nome = "Dra. Ana Souza",
            email,
            senha = "senha-forte-123",
            nomeConselho = "CRM",
            registroConselho = "123456-MS",
            especialidades = new[] { specialtyId },
        });
        var cadastro = await client.PostAsync(
            CadastroProfissionalPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        var sessao = new SessaoCapturada(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!),
            email);

        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var aprovar = new NpgsqlCommand(
            "UPDATE professional_credentialing SET credentialing_status = 'approved' WHERE professional_id = @id",
            connection);
        aprovar.Parameters.AddWithValue("id", sessao.UsuarioId);
        await aprovar.ExecuteNonQueryAsync();
        await using var local = new NpgsqlCommand(
            "INSERT INTO professional_locations (professional_id, city) VALUES (@professional_id, @city)",
            connection);
        local.Parameters.AddWithValue("professional_id", sessao.UsuarioId);
        local.Parameters.AddWithValue("city", "Campo Grande");
        await local.ExecuteNonQueryAsync();

        Autenticar(client, sessao.AccessToken);
        var grade = JsonSerializer.Serialize(new
        {
            duracaoMinutos = 30,
            faixas = new[] { new { diaSemana = 1, inicio = "08:00", fim = "10:00" } },
        });
        var pedido = new HttpRequestMessage(HttpMethod.Put, MinhaDisponibilidadePath)
        {
            Content = new StringContent(grade, Encoding.UTF8, "application/json"),
        };
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(pedido)).StatusCode);
        return sessao;
    }

    private static async Task<SessaoCapturada> CadastrarPacienteAsync(HttpClient client, string nome, string email)
    {
        var corpo = JsonSerializer.Serialize(new { nome, email, senha = "senha-forte-123" });
        var cadastro = await client.PostAsync(
            CadastroPacientePath, new StringContent(corpo, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
        using var payload = JsonDocument.Parse(await cadastro.Content.ReadAsStringAsync());
        return new SessaoCapturada(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!),
            email);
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
