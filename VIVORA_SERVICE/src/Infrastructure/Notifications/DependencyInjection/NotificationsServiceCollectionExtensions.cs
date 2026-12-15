using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using Vivora.Application.Notifications.Email;
using Vivora.Application.Notifications.Policies;
using Vivora.Application.Notifications.Repositories;
using Vivora.Application.Notifications.Services;
using Vivora.Infrastructure.Notifications.Email;
using Vivora.Infrastructure.Notifications.Repositories;

namespace Vivora.Infrastructure.Notifications.DependencyInjection;

/// <summary>
/// Composition root do canal de e-mail (ADR-0009): política, template, transporte SMTP e as
/// portas do worker. Falha-fast na composição se a configuração do canal estiver inválida
/// (padrão SEG-A03/C03) — o app não sobe com um canal de comunicação quebrado.
/// SEG-C01: credenciais SMTP (Email:Smtp:UserName/Password) só via variável de ambiente;
/// o appsettings comitado traz nomes e defaults não produtivos (Mailpit dev — ADR-0012).
/// </summary>
public static class NotificationsServiceCollectionExtensions
{
    public static IServiceCollection AddVivoraNotifications(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IEmailNotificationWorkerRepository, EmailNotificationWorkerRepository>();

        var clientBaseUrl = LerRequerido(configuration, "Email:ClientBaseUrl");
        services.AddSingleton(new RecoveryLinkOptions(clientBaseUrl));
        services.AddSingleton<RecoveryEmailTemplate>();
        services.AddSingleton<AppointmentEmailTemplate>();

        var policy = new EmailDeliveryPolicy(
            maxAttempts: LerInteiro(configuration, "Email:MaxAttempts", padrao: 5),
            backoffDelays: LerEscadaBackoff(configuration["Email:BackoffMinutes"] ?? "1,5,15,60"));
        services.AddSingleton(policy);

        var smtp = new SmtpOptions(
            host: LerRequerido(configuration, "Email:Smtp:Host"),
            port: LerInteiro(configuration, "Email:Smtp:Port", padrao: 1025),
            fromAddress: LerRequerido(configuration, "Email:Smtp:FromAddress"),
            fromDisplayName: configuration["Email:Smtp:FromDisplayName"] ?? "VIVORA",
            userName: configuration["Email:Smtp:UserName"],
            password: configuration["Email:Smtp:Password"],
            useStartTls: bool.TryParse(configuration["Email:Smtp:UseStartTls"], out var tls) && tls,
            timeoutSeconds: LerInteiro(configuration, "Email:Smtp:TimeoutSeconds", padrao: 10));
        ValidarSmtp(smtp);

        services.AddSingleton(smtp);
        services.AddSingleton<IEmailSender, SmtpEmailSender>();

        return services;
    }

    private static void ValidarSmtp(SmtpOptions smtp)
    {
        if (smtp.Port is < 1 or > 65535)
            throw new InvalidOperationException("Email:Smtp:Port fora da faixa válida.");
        if (smtp.TimeoutSeconds < 1)
            throw new InvalidOperationException("Email:Smtp:TimeoutSeconds deve ser positivo.");
        try
        {
            _ = MailboxAddress.Parse(smtp.FromAddress);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("Email:Smtp:FromAddress inválido.");
        }
    }

    private static IReadOnlyList<TimeSpan> LerEscadaBackoff(string valor)
    {
        try
        {
            return valor
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(int.Parse)
                .Select(minutos => TimeSpan.FromMinutes(minutos))
                .ToList();
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Email:BackoffMinutes deve ser lista de minutos inteiros (ex.: 1,5,15,60).");
        }
    }

    private static string LerRequerido(IConfiguration configuration, string chave) =>
        configuration[chave] is { Length: > 0 } valor
            ? valor
            : throw new InvalidOperationException($"A configuração '{chave}' é obrigatória para o canal de e-mail.");

    private static int LerInteiro(IConfiguration configuration, string chave, int padrao)
    {
        if (configuration[chave] is not { Length: > 0 } valor)
            return padrao;
        if (!int.TryParse(valor, out var inteiro))
            throw new InvalidOperationException($"A configuração '{chave}' deve ser um inteiro.");
        return inteiro;
    }
}
