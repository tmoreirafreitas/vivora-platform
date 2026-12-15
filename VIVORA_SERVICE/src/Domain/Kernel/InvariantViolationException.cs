namespace Vivora.Domain.Kernel;

/// <summary>
/// Exceção de violação de invariante por erro de programação (ADR-0008 regra 7, base b):
/// estado que não deveria existir — nunca condição previsível de negócio (isso é <see cref="Result"/>,
/// não exceção). Domain e Application só podem lançar/capturar esta base; é tratada no limite
/// pela Api com o mesmo cuidado de falha técnica (sem pilha, sem dado sensível).
/// </summary>
public sealed class InvariantViolationException : Exception
{
    public InvariantViolationException(string message) : base(message)
    {
    }
}
