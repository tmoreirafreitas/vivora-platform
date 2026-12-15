using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Vivora.IntegrationTests;

/// <summary>Sessão capturada no cadastro: token de acesso e id da conta.</summary>
internal sealed record SessaoClinica(string AccessToken, Guid UsuarioId);

/// <summary>
/// Montagem de cenário do módulo Clinical pela API real: profissional publicado com grade,
/// paciente cadastrado, consulta agendada e marcada como realizada (o que cria o vínculo de
/// atendimento). Compartilhado pelos testes do prontuário para não duplicar o arranjo.
/// </summary>
internal sealed class CenarioClinico(HttpClient client, string connectionString)
{
    public const string MinhaAgendaPath = "/api/profissionais/minha-agenda";

    public static string ProntuarioPath(Guid pacienteId) => $"/api/profissionais/prontuario/{pacienteId}";

    public static string RegistroPath(Guid consultaId) => $"{MinhaAgendaPath}/{consultaId}/registro";

    public static StringContent Json(object corpo) =>
        new(JsonSerializer.Serialize(corpo), Encoding.UTF8, "application/json");

    /// <summary>Segunda-feira estritamente futura no fuso do profissional (America/Sao_Paulo).</summary>
    public static DateOnly ProximaSegunda()
    {
        var hoje = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")));
        var ateSegunda = ((int)DayOfWeek.Monday - (int)hoje.DayOfWeek + 7) % 7;
        return hoje.AddDays(ateSegunda == 0 ? 7 : ateSegunda);
    }

    /// <summary>Horário local (fuso -03 fixo de America/Sao_Paulo) como instante absoluto.</summary>
    public static DateTimeOffset Local(DateOnly data, int hora, int minuto) =>
        new(data.ToDateTime(new TimeOnly(hora, minuto)), TimeSpan.FromHours(-3));

    public static async Task VerificarErroAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string tipo)
    {
        Assert.Equal(esperado, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal(tipo, payload.RootElement.GetProperty("type").GetString());
    }

    public void Autenticar(SessaoClinica sessao) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessao.AccessToken);

    public void Desautenticar() => client.DefaultRequestHeaders.Authorization = null;

    /// <summary>Profissional e paciente com vínculo criado por uma consulta realizada.</summary>
    public async Task<(SessaoClinica Profissional, SessaoClinica Paciente, Guid ConsultaId)> CriarVinculoAsync(
        string nomeProfissional = "Dra. Ana Souza", int hora = 8)
    {
        var profissional = await CriarProfissionalPublicadoComGradeAsync(nomeProfissional);
        var paciente = await CadastrarPacienteAsync();
        var consultaId = await CriarConsultaRealizadaAsync(paciente, profissional, Local(ProximaSegunda(), hora, 0));
        return (profissional, paciente, consultaId);
    }

    /// <summary>Agenda como paciente no instante dado e marca realizada como o dono.</summary>
    public async Task<Guid> CriarConsultaRealizadaAsync(
        SessaoClinica paciente, SessaoClinica profissional, DateTimeOffset inicio)
    {
        var consultaId = await AgendarAsync(paciente, profissional.UsuarioId, inicio);

        Autenticar(profissional);
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsync($"{MinhaAgendaPath}/{consultaId}/marcar-realizada", null)).StatusCode);
        return consultaId;
    }

    /// <summary>Agenda como paciente no instante dado; a consulta fica agendada.</summary>
    public async Task<Guid> AgendarAsync(SessaoClinica paciente, Guid professionalId, DateTimeOffset inicio)
    {
        Autenticar(paciente);
        var agendamento = await client.PostAsync(
            $"/api/profissionais/{professionalId}/consultas",
            Json(new { inicio = inicio.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ") }));
        Assert.Equal(HttpStatusCode.Created, agendamento.StatusCode);
        using var payload = JsonDocument.Parse(await agendamento.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>Profissional recém-cadastrado: credenciamento pendente, sem perfil publicado.</summary>
    public async Task<SessaoClinica> CriarProfissionalAsync(string nome)
    {
        var resposta = await client.PostAsync("/api/profissionais", Json(new
        {
            nome,
            email = $"dra-{Guid.NewGuid():N}@exemplo.com",
            senha = "senha-forte-123",
            nomeConselho = "CRM",
            registroConselho = "123456-MS",
            especialidades = new[] { await BuscarSpecialtyIdAsync("cardiology") },
        }));
        return await LerSessaoAsync(resposta);
    }

    /// <summary>Profissional aprovado, com local e grade de segunda 08:00–10:00 (30 min).</summary>
    public async Task<SessaoClinica> CriarProfissionalPublicadoComGradeAsync(string nome)
    {
        var sessao = await CriarProfissionalAsync(nome);

        await ExecutarAsync(
            "UPDATE professional_credentialing SET credentialing_status = 'approved' WHERE professional_id = @id",
            sessao.UsuarioId);
        await ExecutarAsync(
            "INSERT INTO professional_locations (professional_id, city) VALUES (@id, 'Campo Grande')",
            sessao.UsuarioId);

        Autenticar(sessao);
        var grade = new HttpRequestMessage(HttpMethod.Put, "/api/profissionais/minha-disponibilidade")
        {
            Content = Json(new
            {
                duracaoMinutos = 30,
                faixas = new[] { new { diaSemana = 1, inicio = "08:00", fim = "10:00" } },
            }),
        };
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(grade)).StatusCode);
        return sessao;
    }

    public async Task<SessaoClinica> CadastrarPacienteAsync(string nome = "Paciente Teste")
    {
        var resposta = await client.PostAsync("/api/identidade/pacientes", Json(new
        {
            nome,
            email = $"paciente-{Guid.NewGuid():N}@exemplo.com",
            senha = "senha-forte-123",
        }));
        return await LerSessaoAsync(resposta);
    }

    private static async Task<SessaoClinica> LerSessaoAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return new SessaoClinica(
            payload.RootElement.GetProperty("accessToken").GetString()!,
            Guid.Parse(payload.RootElement.GetProperty("usuario").GetProperty("id").GetString()!));
    }

    private async Task ExecutarAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<Guid> BuscarSpecialtyIdAsync(string code)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT id FROM specialties WHERE code = @code", connection);
        command.Parameters.AddWithValue("code", code);
        var id = await command.ExecuteScalarAsync();
        Assert.NotNull(id);
        return (Guid)id!;
    }
}
