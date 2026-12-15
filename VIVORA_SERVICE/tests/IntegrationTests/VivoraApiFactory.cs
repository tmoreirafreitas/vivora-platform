using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Vivora.IntegrationTests;

[CollectionDefinition("vivora-api")]
public sealed class VivoraApiCollection : ICollectionFixture<VivoraPostgresFixture>;

/// <summary>
/// Host in-process da API (Teste Vivo: WebApplicationFactory, sem servidor externo).
/// A connection string da aplicação é substituída pela do banco do teste.
/// SEG-C01/C03: o app falha na composição sem Auth:Jwt:SigningKey — este factory fornece
/// uma chave aleatória de 256 bits por instanciação (nunca constante comitada) quando o
/// teste não define a sua; <see cref="SigningKeyBase64"/> expõe a chave efetiva para os
/// testes que forjam ou validam tokens (contrato de claims, alg:none, iss/aud).
/// </summary>
public sealed class VivoraApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly IReadOnlyDictionary<string, string?> _settings;
    private readonly Action<IServiceCollection>? _configureTestServices;

    public VivoraApiFactory(
        string connectionString,
        IReadOnlyDictionary<string, string?>? settings = null,
        Action<IServiceCollection>? configureTestServices = null)
    {
        _connectionString = connectionString;
        _settings = settings ?? new Dictionary<string, string?>();
        _configureTestServices = configureTestServices;

        SigningKeyBase64 =
            _settings.TryGetValue("Auth:Jwt:SigningKey", out var chaveDefinida) && !string.IsNullOrEmpty(chaveDefinida)
                ? chaveDefinida
                : Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    }

    /// <summary>Chave Base64 efetiva do host — a mesma que a composição do app valida.</summary>
    public string SigningKeyBase64 { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Production);
        builder.UseSetting("ConnectionStrings:Vivora", _connectionString);

        // SEG-C03: sem a chave o app nem compila a composição — o host de teste sempre a
        // fornece (aleatória por instanciação) quando o teste não sobrescreve.
        if (!_settings.ContainsKey("Auth:Jwt:SigningKey"))
            builder.UseSetting("Auth:Jwt:SigningKey", SigningKeyBase64);

        // SEG-T02: nenhum host de teste dispara SMTP de verdade (o Mailpit do dev é
        // compartilhado e proibido em teste) — o polling do worker de e-mail nasce
        // desligado; os testes do canal executam o caso de uso direto com relógio fake.
        if (!_settings.ContainsKey("Email:Worker:Enabled"))
            builder.UseSetting("Email:Worker:Enabled", "false");

        // Configuração extra por teste (ex.: FaultInjection:Enabled para exercitar o
        // middleware de falha técnica — ADR-0008 regra 7).
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        // Serviços só de teste (ex.: provedor de log de captura para o evento de segurança
        // de reuso — SEG-A07). ConfigureTestServices roda depois da composição do app:
        // registra por último e completa a coleção de provedores de log.
        if (_configureTestServices is not null)
            builder.ConfigureServices(_configureTestServices);
    }
}
