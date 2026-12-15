namespace Vivora.Application.Kernel;

/// <summary>
/// Exceção de falha técnica (ADR-0008 regra 7, base a): persistência, conexão, SMTP, timeout —
/// infraestrutura. Nasce na Infrastructure e é tratada no limite pela Api por um único
/// middleware; Domain e Application não lançam nem capturam esta base (bloqueado em
/// ResultCanonicoArchitectureTests).
/// </summary>
public sealed class TechnicalFailureException : Exception
{
    public TechnicalFailureException(string message) : base(message)
    {
    }

    public TechnicalFailureException(string message, Exception inner) : base(message, inner)
    {
    }
}