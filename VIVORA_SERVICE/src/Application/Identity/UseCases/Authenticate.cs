using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Domain.Identity;

using Vivora.Application.Identity.Commands;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Responses;
using Vivora.Application.Identity.Security;
using Vivora.Application.Identity.Services;
namespace Vivora.Application.Identity.UseCases;

/// <summary>
/// AC3/AC4 (HU-002): autenticação com e-mail + senha. Credenciais corretas abrem a sessão
/// (access JWT de claims mínimas — SEG-A03 — + refresh opaco — SEG-A05) na MESMA transação
/// do upgrade de hash quando o custo gravado está abaixo da política (SEG-A02: teste
/// mandado <c>Deve_Atualizar_Hash_da_Senha_Quando_Custo_For_Menor_Que_A_Politica</c>).
/// Credenciais incorretas devolvem UM erro genérico tipado <c>credenciais-invalidas</c>
/// (AC4/SEG-A11) — sem distinguir conta inexistente de senha errada; a equalização de
/// tempo usa a verificação de um hash dummy quando a conta não existe. O papel sai da
/// tabela-âncora da conta (decisão M4 — patients ou professionals) — nunca de coluna role
/// em users; o credenciamento pendente do profissional não bloqueia a autenticação (HU-003).
/// </summary>
public sealed class Authenticate(
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IPasswordHasher passwordHasher,
    IAccountFailureTracker accountFailureTracker,
    AccountRoleResolver roleResolver,
    SessionIssuer sessionIssuer,
    IUnitOfWork unitOfWork)
{
    /// <summary>
    /// Hash BCrypt (custo 11) de um valor dummy — usado SOMENTE para equalizar o tempo de
    /// resposta quando a conta não existe (SEG-A11): a verificação acontece do mesmo jeito
    /// e nunca revela se o e-mail está cadastrado. Nenhum valor real de usuário casa com
    /// este hash (exigiria a pré-imagem do dummy); o custo acompanha o mínimo da política.
    /// </summary>
    private const string DummyPasswordHash =
        "$2a$11$l6kGYeBEH4ZHPDHVpWhoo.tQS8tTd9ZQgHINd.wMJqfl90wuSZJdi";

    public async Task<Result<SessaoEmitida>> ExecuteAsync(
        AuthenticateCommand command,
        CancellationToken cancellationToken)
    {
        // Normalização igual ao cadastro (AC1): a borda só valida formato.
        var email = command.Email.Trim().ToLowerInvariant();
        var user = await userRepository.GetByEmailAsync(email, cancellationToken);

        // SEG-A12: 5 falhas da CONTA em 15min fecham o acesso temporário — o portão é
        // consultado só quando a conta existe (e-mail inexistente não tem histórico nem
        // resposta diferenciada — SEG-A11 preservado). O BCrypt abaixo roda em todas as
        // tentativas que seguem, mantendo o tempo de resposta equivalente.
        if (user is not null && accountFailureTracker.BlockedRetryAfterSeconds(email) is int espera)
            return Result<SessaoEmitida>.Fail(IdentityErrors.LoginBloqueado(espera));

        // SEG-A11: a verificação roda SEMPRE — contra o hash real quando a conta existe e
        // contra o dummy quando não existe — para que "e-mail inexistente" e "senha errada"
        // custem o mesmo tempo e devolvam exatamente a mesma resposta.
        var senhaValida = user is not null
            ? passwordHasher.Verify(command.Password, user.PasswordHash)
            : passwordHasher.Verify(command.Password, DummyPasswordHash);

        if (user is null || !senhaValida)
        {
            // A contagem por conta pune só tentativa errada de conta existente (SEG-A12);
            // e-mail inexistente não alimenta contador nenhum (SEG-A11).
            if (user is not null)
                accountFailureTracker.RecordFailure(email);
            return Result<SessaoEmitida>.Fail(IdentityErrors.CredenciaisInvalidas);
        }

        // Credenciais corretas reabrem o portão — o limite pune a sequência de falhas.
        accountFailureTracker.Reset(email);

        // M4: o papel é declarado pela tabela-âncora única da conta (patients ou
        // professionals) — conta sem âncora é violação de invariante, lançada pelo resolver.
        var papel = await roleResolver.ResolveAsync(user.Id, cancellationToken);

        // SEG-A02: upgrade de hash no próprio login — a entidade está com change tracking
        // (IUserRepository) e o unit of work grava o novo hash na MESMA transação da sessão.
        if (passwordHasher.NeedsRehash(user.PasswordHash))
            user.ChangePasswordHash(passwordHasher.Hash(command.Password));

        var (access, refreshToken, refreshTokenValue) =
            sessionIssuer.OpenSession(user.Id, papel);
        await refreshTokenRepository.AddAsync(refreshToken, cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<SessaoEmitida>.Fail([.. commit.Errors]);

        return Result<SessaoEmitida>.Ok(new SessaoEmitida(
            user.Id,
            user.FullName,
            user.Email,
            papel,
            access.Valor,
            access.ExpiresInSeconds,
            refreshTokenValue,
            refreshToken.ExpiresAt));
    }
}
