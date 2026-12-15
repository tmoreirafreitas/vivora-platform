using Vivora.Application.Identity.Security;

namespace Vivora.Infrastructure.Identity.Security;

/// <summary>
/// Hash de senha BCrypt (SEG-A01 / AC1): biblioteca consolidada BCrypt.Net-Next 4.2.1
/// (MIT, sem dependências no net10). O custo vem da configuração validada fail-fast na
/// composição (Auth:Password:WorkFactor ≥ 11) — abaixo do mínimo a aplicação nem sobe.
/// <see cref="BCrypt.Net.BCrypt.PasswordNeedsRehash"/> alimenta o upgrade no login
/// (SEG-A02), resolvido na mesma transação do commit da sessão.
/// </summary>
public sealed class BcryptPasswordHasher(int workFactor) : IPasswordHasher
{
    public string Hash(string senha) => BCrypt.Net.BCrypt.HashPassword(senha, workFactor);

    public bool Verify(string senha, string hash) => BCrypt.Net.BCrypt.Verify(senha, hash);

    public bool NeedsRehash(string hash) => BCrypt.Net.BCrypt.PasswordNeedsRehash(hash, workFactor);
}
