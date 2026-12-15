namespace Vivora.Application.Identity.Security;

/// <summary>
/// Contrato de hash de senha (SEG-A01): o algoritmo (BCrypt, custo ≥ 11 configurável) fica
/// confinado à Infrastructure — a Application nunca conhece detalhes criptográficos.
/// <see cref="NeedsRehash"/> sinaliza hash guardado com custo abaixo da política atual,
/// permitindo o upgrade no login na mesma transação (SEG-A02).
/// </summary>
public interface IPasswordHasher
{
    /// <summary>Gera o hash da senha em claro — a senha nunca é persistida nem logada.</summary>
    string Hash(string senha);

    /// <summary>Verifica a senha em claro contra o hash guardado.</summary>
    bool Verify(string senha, string hash);

    /// <summary>True quando o hash guardado tem custo abaixo da política atual (SEG-A02).</summary>
    bool NeedsRehash(string hash);
}
