using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Vivora.Application.Availability.Services;

namespace Vivora.IntegrationTests;

/// <summary>
/// HU-007 AC3 — bloqueio sobre período com consultas marcadas: o Scheduling só nasce na
/// HU-008, então o host de teste substitui o adaptador vazio de
/// <see cref="IProfessionalAppointmentsReader"/> por um leitor com consultas de pé fixas —
/// o endpoint real devolve 409 com a orientação de cancelar antes, sem persistir o
/// bloqueio, e os horários ocupados somem da leitura pública. Quando a HU-008 existir, o
/// adaptador registrado passa a ler as consultas reais e estes cenários seguem valendo
/// contra o banco.
/// </summary>
[Collection("vivora-api")]
public sealed class DisponibilidadeConflitoIntegrationTests
{
    private const string CadastroProfissionalPath = "/api/profissionais";
    private const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    private const string MinhasExcecoesPath = "/api/profissionais/minhas-excecoes";

    private readonly VivoraPostgresFixture _postgres;

    public DisponibilidadeConflitoIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_RecusarBloqueioComAviso_QuandoPeriodoTemConsultaMarcada()
    {
        var segunda = ProximaSegunda();
        ConsultasFakeReader.Consultas =
            [new BusyPeriod(Local(segunda, 9, 0), Local(segunda, 9, 30))];
        using var factory = CriarFactoryComConsultas();
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        var resposta = await CriarExcecaoAsync(client,
            $"{segunda:yyyy-MM-dd}T00:00:00", $"{segunda.AddDays(1):yyyy-MM-dd}T00:00:00");

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("periodo-com-consultas", payload.RootElement.GetProperty("type").GetString());
        Assert.Contains("Cancele as consultas", payload.RootElement.GetProperty("detail").GetString());

        // O bloqueio recusado não foi persistido.
        var leitura = await client.GetAsync(MinhasExcecoesPath);
        using var payloadLeitura = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        Assert.Empty(payloadLeitura.RootElement.GetProperty("itens").EnumerateArray());
        Assert.Equal(0, payloadLeitura.RootElement.GetProperty("totalRegistros").GetInt32());
    }

    [Fact]
    public async Task Deve_AceitarBloqueio_QuandoPeriodoNaoTemConsultaMarcada()
    {
        var segunda = ProximaSegunda();
        ConsultasFakeReader.Consultas =
            [new BusyPeriod(Local(segunda, 9, 0), Local(segunda, 9, 30))];
        using var factory = CriarFactoryComConsultas();
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalAsync(client);
        Autenticar(client, sessao.AccessToken);

        // Bloqueio na terça: a consulta da segunda não o toca.
        var terca = segunda.AddDays(1);
        var resposta = await CriarExcecaoAsync(client,
            $"{terca:yyyy-MM-dd}T00:00:00", $"{terca.AddDays(1):yyyy-MM-dd}T00:00:00");

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
    }

    [Fact]
    public async Task Deve_ExcluirHorarioOcupadoDaLeitura_QuandoConsultaEstiverDePe()
    {
        var segunda = ProximaSegunda();
        ConsultasFakeReader.Consultas =
            [new BusyPeriod(Local(segunda, 8, 0), Local(segunda, 8, 30))];
        using var factory = CriarFactoryComConsultas();
        var client = factory.CreateClient();
        var sessao = await CriarProfissionalPublicadoAsync(client);
        Autenticar(client, sessao.AccessToken);
        var corpoGrade = JsonSerializer.Serialize(new
        {
            duracaoMinutos = 30,
            faixas = new[] { new { diaSemana = 1, inicio = "08:00", fim = "10:00" } },
        });
        var grade = await client.PutAsync(MinhaDisponibilidadePath,
            new StringContent(corpoGrade, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, grade.StatusCode);
        client.DefaultRequestHeaders.Authorization = null;

        var inicio = Local(segunda, 0, 0).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");
        var fim = Local(segunda.AddDays(1), 0, 0).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");
        var resposta = await client.GetAsync(
            $"/api/profissionais/{sessao.UsuarioId}/horarios-livres" +
            $"?inicio={Uri.EscapeDataString(inicio)}&fim={Uri.EscapeDataString(fim)}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(3, payload.RootElement.GetProperty("totalRegistros").GetInt32());
        var horarios = payload.RootElement.GetProperty("itens").EnumerateArray()
            .Select(item => item.GetProperty("inicio").GetDateTimeOffset()).ToList();
        Assert.DoesNotContain(Local(segunda, 8, 0), horarios);
    }

    // ── infraestrutura do cenário ────────────────────────────────────────────────

    private VivoraApiFactory CriarFactoryComConsultas() =>
        new(_postgres.ConnectionString, configureTestServices: services =>
            services.AddScoped<IProfessionalAppointmentsReader, ConsultasFakeReader>());

    /// <summary>Leitor de consultas de Scheduling para o cenário: devolve só o que cruza a janela pedida.</summary>
    private sealed class ConsultasFakeReader : IProfessionalAppointmentsReader
    {
        public static IReadOnlyList<BusyPeriod> Consultas { get; set; } = [];

        public Task<IReadOnlyList<BusyPeriod>> ListOverlappingAsync(
            Guid professionalId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<BusyPeriod>>(
                Consultas.Where(c => from < c.EndsAt && c.StartsAt < to).ToList());
    }

    // ── helpers ──────────────────────────────────────────────────────────────────

    private sealed record SessaoCapturada(string AccessToken, Guid UsuarioId);

    private static DateOnly ProximaSegunda()
    {
        var hoje = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")));
        var ateSegunda = ((int)DayOfWeek.Monday - (int)hoje.DayOfWeek + 7) % 7;
        return hoje.AddDays(ateSegunda == 0 ? 7 : ateSegunda);
    }

    private static DateTimeOffset Local(DateOnly data, int hora, int minuto) =>
        new DateTimeOffset(data.ToDateTime(new TimeOnly(hora, minuto)), TimeSpan.FromHours(-3)).ToUniversalTime();

    private static void Autenticar(HttpClient client, string accessToken) =>
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

    private static async Task<HttpResponseMessage> CriarExcecaoAsync(
        HttpClient client, string inicioLocal, string fimLocal)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            tipo = "day_off",
            inicioLocal,
            fimLocal,
            motivo = (string?)null,
        });
        return await client.PostAsync(
            MinhasExcecoesPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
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

    private async Task<SessaoCapturada> CriarProfissionalPublicadoAsync(HttpClient client)
    {
        var sessao = await CriarProfissionalAsync(client);
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var aprovar = new NpgsqlCommand(
            "UPDATE professional_credentialing SET credentialing_status = 'approved' WHERE professional_id = @id",
            connection);
        aprovar.Parameters.AddWithValue("id", sessao.UsuarioId);
        await aprovar.ExecuteNonQueryAsync();
        await using var local = new NpgsqlCommand(
            "INSERT INTO professional_locations (professional_id, city) VALUES (@id, 'Campo Grande')",
            connection);
        local.Parameters.AddWithValue("id", sessao.UsuarioId);
        await local.ExecuteNonQueryAsync();
        return sessao;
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
