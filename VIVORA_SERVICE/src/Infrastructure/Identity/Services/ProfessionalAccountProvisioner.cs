using Vivora.Domain.Kernel;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Responses;
using Vivora.Application.Identity.Security;
using Vivora.Application.Identity.Services;
using Vivora.Application.Profiles.Services;
using Vivora.Domain.Identity;

namespace Vivora.Infrastructure.Identity.Services;

/// <summary>
/// Adaptador do dono (Identity) do contrato consumidor de Profiles (ADR-0001 R1/R2):
/// provisiona user + âncora professionals + sessão imediata do profissional SEM consolidar —
/// o commit é do caso de uso de cadastro, dono da transação única que também grava o
/// credenciamento. Espelha o cadastro de paciente (mesma normalização já aplicada pelo
/// chamador, hash BCrypt, sessão na mesma operação); o e-mail duplicado sai pelo erro tipado
/// da HU-002 e a corrida fecha na constraint ux_users_email.
/// </summary>
internal sealed class ProfessionalAccountProvisioner(
    IUserRepository userRepository,
    IProfessionalRepository professionalRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IPasswordHasher passwordHasher,
    SessionIssuer sessionIssuer) : IProfessionalAccountProvisioner
{
    public async Task<Result<SessaoEmitida>> ProvisionWithSessionAsync(
        string nome,
        string emailNormalizado,
        string senha,
        CancellationToken cancellationToken)
    {
        if (await userRepository.GetByEmailAsync(emailNormalizado, cancellationToken) is not null)
            return Result<SessaoEmitida>.Fail(IdentityErrors.EmailDuplicado);

        var user = User.Create(
            Guid.CreateVersion7(), emailNormalizado, passwordHasher.Hash(senha), nome);

        await userRepository.AddAsync(user, cancellationToken);
        await professionalRepository.AddAsync(Professional.Create(user.Id), cancellationToken);

        var (access, refreshToken, refreshTokenValue) =
            sessionIssuer.OpenSession(user.Id, IdentityRoles.Profissional);
        await refreshTokenRepository.AddAsync(refreshToken, cancellationToken);

        return Result<SessaoEmitida>.Ok(new SessaoEmitida(
            user.Id,
            user.FullName,
            user.Email,
            IdentityRoles.Profissional,
            access.Valor,
            access.ExpiresInSeconds,
            refreshTokenValue,
            refreshToken.ExpiresAt));
    }
}
