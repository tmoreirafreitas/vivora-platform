namespace Vivora.IntegrationTests;

/// <summary>
/// Relógio controlável para os testes do canal de e-mail (ADR-0009: "cronômetro controlado" —
/// backoff, vencimento e janela testados sem sleep). Substitui o TimeProvider da composição
/// via hook do factory; o parâmetro `agora` do caso de uso vem do mesmo relógio.
/// </summary>
internal sealed class RelogioFake : TimeProvider
{
    private DateTimeOffset _agora;

    public RelogioFake(DateTimeOffset inicio) => _agora = inicio;

    public override DateTimeOffset GetUtcNow() => _agora;

    public void Avancar(TimeSpan delta) => _agora += delta;
}
