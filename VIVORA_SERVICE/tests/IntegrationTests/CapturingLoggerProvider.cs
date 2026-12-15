using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Vivora.IntegrationTests;

/// <summary>
/// Provedor de log de captura (infra de teste): guarda as linhas emitidas pelo host para
/// asserções de observabilidade e segurança. SEG-A07 exige evento de segurança com id de
/// sessão + correlation id e SEM o token (Premissa VI) — só um log capturado prova isso.
/// </summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<CapturedLog> _entries = new();

    /// <summary>Captura imutável das linhas registradas até o momento (thread-safe).</summary>
    public IReadOnlyList<CapturedLog> Entries => _entries.ToArray();

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, _entries);

    public void Dispose()
    {
        // Sem recursos a liberar — as entradas vivem na fila compartilhada.
    }

    private sealed class CapturingLogger(
        string categoryName,
        ConcurrentQueue<CapturedLog> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            entries.Enqueue(new CapturedLog(
                categoryName,
                logLevel,
                formatter is null ? state?.ToString() ?? string.Empty : formatter(state, exception)));
    }
}

/// <summary>Linha de log capturada: categoria (tipo que logou), nível e mensagem formatada.</summary>
/// <param name="Category">Categoria do logger (nome do tipo — ex.: um caso de uso).</param>
/// <param name="Level">Nível da linha (Information/Warning/Error…).</param>
/// <param name="Message">Mensagem já formatada pelos valores estruturados.</param>
public sealed record CapturedLog(string Category, LogLevel Level, string Message);
