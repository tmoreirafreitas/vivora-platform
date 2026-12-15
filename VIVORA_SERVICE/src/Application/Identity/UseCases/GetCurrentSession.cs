
using Vivora.Domain.Kernel;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Responses;
using Vivora.Application.Identity.Services;
namespace Vivora.Application.Identity.UseCases;

public sealed class GetCurrentSession(
    IUserRepository userRepository,
    AccountRoleResolver roleResolver)
{
    public async Task<Result<SessaoAtual>> ExecuteAsync(Guid usuarioId, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(usuarioId, cancellationToken);
        if (user is null)
            return Result<SessaoAtual>.Fail(IdentityErrors.SessaoInvalida);

        // M4: papel declarado pela âncora única da conta (patients ou professionals);
        // conta sem âncora é invariante violado — exceção do resolver, tratada na borda.
        var papel = await roleResolver.ResolveAsync(user.Id, cancellationToken);

        return Result<SessaoAtual>.Ok(new SessaoAtual(user.Id, user.FullName, user.Email, papel));
    }
}
