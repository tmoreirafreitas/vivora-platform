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
/// AC1 (HU-002): cadastro de paciente — cria user + patient (o papel é declarado pela
/// tabela-âncora, decisão M4), normaliza o e-mail (trim + minúsculas), guarda o hash
/// BCrypt (SEG-A01, custo ≥ 11) e abre a sessão imediata (access + refresh) na MESMA
/// transação — sem confirmação de e-mail (decisão de produto HU-002).
/// E-mail já em uso é o erro tipado <c>email-duplicado</c> (AC2): verificação antecipada
/// aqui para o caminho comum; a corrida entre requisições simultâneas fecha pela
/// constraint ux_users_email, mapeada pelo unit of work com rollback automático.
/// </summary>
public sealed class RegisterPatient(
    IUserRepository userRepository,
    IPatientRepository patientRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IPasswordHasher passwordHasher,
    SessionIssuer sessionIssuer,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<SessaoEmitida>> ExecuteAsync(
        RegisterPatientCommand command,
        CancellationToken cancellationToken)
    {
        // AC1: normalização do e-mail no caso de uso — a borda só valida formato.
        var email = command.Email.Trim().ToLowerInvariant();

        // AC2 (caminho comum): verificação antecipada antes de gravar qualquer coisa.
        if (await userRepository.GetByEmailAsync(email, cancellationToken) is not null)
            return Result<SessaoEmitida>.Fail(IdentityErrors.EmailDuplicado);

        // v7 ordenado no tempo gerado pela aplicação (PG17 não tem uuidv7()); o DEFAULT
        // gen_random_uuid() do banco é a rede de segurança (UserConfiguration). A fábrica
        // do Domínio concentra nascimento e invariantes da conta (Premissa III).
        var user = User.Create(
            Guid.CreateVersion7(), email, passwordHasher.Hash(command.Password), command.FullName);

        await userRepository.AddAsync(user, cancellationToken);
        await patientRepository.AddAsync(Patient.Create(user.Id), cancellationToken);

        // AC1: sessão imediata — access JWT no corpo + refresh opaco pendente de persistência.
        var (access, refreshToken, refreshTokenValue) =
            sessionIssuer.OpenSession(user.Id, IdentityRoles.Paciente);
        await refreshTokenRepository.AddAsync(refreshToken, cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<SessaoEmitida>.Fail([.. commit.Errors]);

        return Result<SessaoEmitida>.Ok(new SessaoEmitida(
            user.Id,
            user.FullName,
            user.Email,
            IdentityRoles.Paciente,
            access.Valor,
            access.ExpiresInSeconds,
            refreshTokenValue,
            refreshToken.ExpiresAt));
    }
}
