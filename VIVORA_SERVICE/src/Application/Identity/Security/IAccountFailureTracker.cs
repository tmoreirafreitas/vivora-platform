namespace Vivora.Application.Identity.Security;

/// <summary>
/// Portão de tentativas por conta (SEG-A12): a regra VIVORA conta FALHAS de credencial da
/// conta normalizada — 5 em 15 minutos fecham a conta por um tempo (parâmetros do kickoff).
/// Não é o limitador de IP da borda (transporte): aqui a contagem é por conta e só cresce
/// com tentativa errada — logins corretos não fecham a conta e reabrem o portão.
/// </summary>
public interface IAccountFailureTracker
{
    /// <summary>
    /// Segundos até a próxima tentativa permitida quando a conta estourou o limite;
    /// null quando a tentativa pode seguir.
    /// </summary>
    int? BlockedRetryAfterSeconds(string normalizedEmail);

    /// <summary>Registra uma falha de credencial da conta (janela móvel).</summary>
    void RecordFailure(string normalizedEmail);

    /// <summary>credenciais corretas reabrem o portão (o limite pune falhas, não uso).</summary>
    void Reset(string normalizedEmail);
}
