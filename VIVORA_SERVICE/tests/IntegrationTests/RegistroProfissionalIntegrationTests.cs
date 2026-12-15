using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Vivora.Domain.Identity;
using Vivora.Domain.Profiles;

namespace Vivora.IntegrationTests;

/// <summary>
/// AC1–AC3 (HU-003) atravessando a borda HTTP real e o banco real: POST /api/profissionais cria
/// a conta (user + âncora professionals, e-mail único compartilhado com o paciente), o
/// credenciamento com status pending, os vínculos com as especialidades do catálogo e o envio
/// inicial — tudo numa transação só — e abre a sessão imediata com papel profissional.
/// Cadastro incompleto (sem conselho ou sem especialidade) e especialidade fora do catálogo
/// ativo são recusados sem gravar nada; e-mail duplicado (inclusive de paciente) devolve o
/// mesmo 409 tipado da HU-002.
/// </summary>
[Collection("vivora-api")]
public sealed class RegistroProfissionalIntegrationTests
{
    private const string CadastroPath = "/api/profissionais";
    private const string CadastroPacientePath = "/api/identidade/pacientes";

    private readonly VivoraPostgresFixture _postgres;

    public RegistroProfissionalIntegrationTests(VivoraPostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Deve_CriarProfissionalPendenteESessao_QuandoPedidoDeCadastroForValido()
    {
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var pediatriaId = await BuscarSpecialtyIdPorCodeAsync("pediatrics");
        var email = $"dra-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await CadastrarAsync(
            client, "Dra. Ana Souza", email, "senha-forte-123",
            "CRM", "123456-MS", [cardiologiaId, pediatriaId]);

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        var usuario = raiz.GetProperty("usuario");
        var usuarioId = Guid.Parse(usuario.GetProperty("id").GetString()!);
        Assert.Equal("Dra. Ana Souza", usuario.GetProperty("nome").GetString());
        Assert.Equal(email, usuario.GetProperty("email").GetString());
        Assert.Equal("profissional", usuario.GetProperty("papel").GetString());
        Assert.Equal(3, raiz.GetProperty("accessToken").GetString()!.Split('.').Length);

        // Banco: user + âncora + credenciamento pending + especialidades + envio inicial + sessão.
        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);

        var user = await contexto.Set<User>().FirstOrDefaultAsync(u => u.Id == usuarioId);
        Assert.NotNull(user);
        Assert.Equal(email, user!.Email);
        Assert.StartsWith("$2", user.PasswordHash);

        var ancora = await contexto.Set<Professional>().FirstOrDefaultAsync(p => p.Id == usuarioId);
        Assert.NotNull(ancora);
        Assert.Equal("America/Sao_Paulo", ancora!.Timezone);

        var credenciamento = await contexto.Set<ProfessionalCredentialing>()
            .FirstOrDefaultAsync(c => c.ProfessionalId == usuarioId);
        Assert.NotNull(credenciamento);
        Assert.Equal(CredentialingStatus.Pending, credenciamento!.Status);
        Assert.Equal("CRM", credenciamento.CouncilName);
        Assert.Equal("123456-MS", credenciamento.CouncilRegistration);

        var especialidades = await contexto.Set<ProfessionalSpecialty>()
            .Where(ps => ps.ProfessionalId == usuarioId)
            .Select(ps => ps.SpecialtyId)
            .ToListAsync();
        Assert.Equal(2, especialidades.Count);
        Assert.Contains(cardiologiaId, especialidades);
        Assert.Contains(pediatriaId, especialidades);

        var envios = await contexto.Set<CredentialingSubmission>()
            .Where(s => s.ProfessionalId == usuarioId)
            .ToListAsync();
        Assert.Single(envios);

        var tokens = await contexto.Set<RefreshToken>().Where(t => t.UserId == usuarioId).ToListAsync();
        Assert.Single(tokens);
    }

    [Fact]
    public async Task Deve_RejeitarCadastroSemNomeDoConselho_QuandoConselhoForVazio()
    {
        var especialidadeId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var email = $"semconselho-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await CadastrarAsync(
            client, "Dr. Breno Lima", email, "senha-forte-123",
            "   ", "123456-MS", [especialidadeId]);

        await VerificarErroDeCampoAsync(resposta, "NomeConselho");
        Assert.Null(await BuscarUsuarioPorEmailAsync(email));
    }

    [Fact]
    public async Task Deve_RejeitarCadastroSemRegistroDoConselho_QuandoRegistroForApenasEspacos()
    {
        var especialidadeId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        var email = $"semregistro-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await CadastrarAsync(
            client, "Dra. Carla Reis", email, "senha-forte-123",
            "CRM", "   ", [especialidadeId]);

        await VerificarErroDeCampoAsync(resposta, "RegistroConselho");
        Assert.Null(await BuscarUsuarioPorEmailAsync(email));
    }

    [Fact]
    public async Task Deve_RejeitarCadastroSemEspecialidade_QuandoListaForVazia()
    {
        var email = $"semespecialidade-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await CadastrarAsync(
            client, "Dr. Davi Melo", email, "senha-forte-123",
            "CRM", "123456-MS", []);

        await VerificarErroDeCampoAsync(resposta, "Especialidades");
        Assert.Null(await BuscarUsuarioPorEmailAsync(email));
    }

    [Fact]
    public async Task Deve_RejeitarEspecialidadeInexistente_QuandoIdNaoExistirNoCatalogo()
    {
        var email = $"inexistente-{Guid.NewGuid():N}@exemplo.com";
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var resposta = await CadastrarAsync(
            client, "Dra. Elisa Prado", email, "senha-forte-123",
            "CRM", "123456-MS", [Guid.NewGuid()]);

        await VerificarEspecialidadeInvalidaAsync(resposta);
        Assert.Null(await BuscarUsuarioPorEmailAsync(email));
    }

    [Fact]
    public async Task Deve_RejeitarEspecialidadeInativa_QuandoIdEstiverInativaNoCatalogo()
    {
        var codeInativo = $"inativa-{Guid.NewGuid():N}";
        var specialtyId = await InserirSpecialtyInativaAsync(codeInativo);
        try
        {
            var email = $"inativauso-{Guid.NewGuid():N}@exemplo.com";
            using var factory = new VivoraApiFactory(_postgres.ConnectionString);
            var client = factory.CreateClient();

            var resposta = await CadastrarAsync(
                client, "Dr. Fabio Nunes", email, "senha-forte-123",
                "CRM", "123456-MS", [specialtyId]);

            await VerificarEspecialidadeInvalidaAsync(resposta);
            Assert.Null(await BuscarUsuarioPorEmailAsync(email));
        }
        finally
        {
            await RemoverSpecialtyAsync(codeInativo);
        }
    }

    [Fact]
    public async Task Deve_RetornarEmailDuplicado_QuandoEmailJaForDePaciente()
    {
        // users é a raiz compartilhada: o e-mail único vale para os três papéis (DER §1.1 M4).
        var email = $"paciente-depois-profissional-{Guid.NewGuid():N}@exemplo.com";
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var cadastroPaciente = await CadastrarPacienteAsync(client, email);
        Assert.Equal(HttpStatusCode.Created, cadastroPaciente.StatusCode);

        var resposta = await CadastrarAsync(
            client, "Dr. Outro Nome", email, "senha-forte-456",
            "CRM", "999999-MS", [cardiologiaId]);

        await VerificarEmailDuplicadoAsync(resposta);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var usuarios = await contexto.Set<User>().Where(u => u.Email == email).ToListAsync();
        var usuario = Assert.Single(usuarios);
        Assert.Empty(await contexto.Set<Professional>()
            .Where(p => p.Id == usuario.Id).ToListAsync());
        Assert.Empty(await contexto.Set<ProfessionalCredentialing>()
            .Where(c => c.ProfessionalId == usuario.Id).ToListAsync());
    }

    [Fact]
    public async Task Deve_RetornarEmailDuplicado_QuandoEmailJaForDeProfissional()
    {
        var email = $"profissional-duplicado-{Guid.NewGuid():N}@exemplo.com";
        var cardiologiaId = await BuscarSpecialtyIdPorCodeAsync("cardiology");
        using var factory = new VivoraApiFactory(_postgres.ConnectionString);
        var client = factory.CreateClient();

        var primeiro = await CadastrarAsync(
            client, "Dra. Ana Souza", email, "senha-forte-123",
            "CRM", "123456-MS", [cardiologiaId]);
        Assert.Equal(HttpStatusCode.Created, primeiro.StatusCode);

        var segundo = await CadastrarAsync(
            client, "Outra Pessoa", $"  {email.ToUpperInvariant()}  ", "senha-forte-456",
            "CRP", "654321-MS", [cardiologiaId]);

        await VerificarEmailDuplicadoAsync(segundo);

        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        var usuarios = await contexto.Set<User>().Where(u => u.Email == email).ToListAsync();
        Assert.Single(usuarios);
    }

    private static async Task VerificarEmailDuplicadoAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal("email-duplicado", raiz.GetProperty("type").GetString());

        var erros = raiz.GetProperty("errors").EnumerateArray().ToList();
        var erro = Assert.Single(erros);
        Assert.Equal("email-duplicado", erro.GetProperty("code").GetString());
        Assert.Equal("email", erro.GetProperty("field").GetString());
    }

    private static async Task VerificarEspecialidadeInvalidaAsync(HttpResponseMessage resposta)
    {
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;

        var erros = raiz.GetProperty("errors").EnumerateArray().ToList();
        var erro = Assert.Single(erros);
        Assert.Equal("especialidade-invalida", erro.GetProperty("code").GetString());
        Assert.Equal("especialidades", erro.GetProperty("field").GetString());
    }

    private static async Task VerificarErroDeCampoAsync(HttpResponseMessage resposta, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        using var payload = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = payload.RootElement;
        Assert.Equal(400, raiz.GetProperty("status").GetInt32());

        var erros = raiz.GetProperty("errors").EnumerateArray().ToList();
        Assert.Contains(erros, erro => erro.GetProperty("field").GetString() == campo);
    }

    private static async Task<HttpResponseMessage> CadastrarAsync(
        HttpClient client,
        string nome,
        string email,
        string senha,
        string nomeConselho,
        string registroConselho,
        Guid[] especialidades)
    {
        var corpo = JsonSerializer.Serialize(new
        {
            nome,
            email,
            senha,
            nomeConselho,
            registroConselho,
            especialidades,
        });
        return await client.PostAsync(CadastroPath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private static async Task<HttpResponseMessage> CadastrarPacienteAsync(HttpClient client, string email)
    {
        var corpo = JsonSerializer.Serialize(new { nome = "Paciente Preexistente", email, senha = "senha-forte-123" });
        return await client.PostAsync(CadastroPacientePath, new StringContent(corpo, Encoding.UTF8, "application/json"));
    }

    private async Task<User?> BuscarUsuarioPorEmailAsync(string email)
    {
        await using var contexto = VivoraPostgresFixture.CreateContext(_postgres.ConnectionString);
        return await contexto.Set<User>().FirstOrDefaultAsync(u => u.Email == email);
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

    private async Task<Guid> InserirSpecialtyInativaAsync(string code)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO specialties (code, name, active)
            VALUES (@code, 'Especialidade Inativa da Teste', false)
            RETURNING id
            """, connection);
        command.Parameters.AddWithValue("code", code);
        var id = await command.ExecuteScalarAsync();
        return (Guid)id!;
    }

    private async Task RemoverSpecialtyAsync(string code)
    {
        await using var connection = new NpgsqlConnection(_postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "DELETE FROM specialties WHERE code = @code", connection);
        command.Parameters.AddWithValue("code", code);
        await command.ExecuteNonQueryAsync();
    }
}
