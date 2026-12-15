using Vivora.Domain.Identity;

namespace Vivora.Application.Identity.Repositories;

/// <summary>
/// Repositório da tabela-âncora do papel administrador (admins — DER §1.2, decisão M4): o
/// papel é declarado pela âncora, nunca por coluna role em users. A conta de administrador
/// nasce só pelo seed operacional na subida (ADR-0007 D7); a autenticação lê a âncora para
/// declarar o papel admin no access JWT e na resposta da sessão.
/// </summary>
public interface IAdminRepository
{
    Task AddAsync(Admin admin, CancellationToken cancellationToken);

    Task<Admin?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
