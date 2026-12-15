using Vivora.Application.Availability.Commands;
using Vivora.Application.Availability.Errors;
using Vivora.Application.Availability.Repositories;
using Vivora.Application.Availability.Responses;
using Vivora.Application.Availability.Services;
using Vivora.Application.Kernel;
using Vivora.Domain.Availability;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Availability.UseCases;

/// <summary>
/// Criar um bloqueio pontual (HU-007 AC2/AC3): converte o relógio local do profissional ao
/// UTC no fuso da âncora e recusa, em ordem, período inexistente no fuso, intervalo
/// invertido após a conversão, período já encerrado, sobreposição com bloqueio existente e
/// — por último, com a orientação de cancelar antes — período com consultas marcadas,
/// lidas do contrato de Scheduling (ADR-0001/R2). A exceção nunca cancela consulta.
/// </summary>
public sealed class CriarExcecao(
    IAvailabilityExceptionRepository exceptionRepository,
    IProfessionalTimezoneReader timezoneReader,
    IProfessionalAppointmentsReader appointmentsReader,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<ExcecaoResumo>> ExecuteAsync(
        CriarExcecaoCommand command, CancellationToken cancellationToken)
    {
        var timezone = await TimezoneExigido.ObterAsync(
            timezoneReader, command.ProfessionalId, cancellationToken);

        if (!TryConvertLocal(command.InicioLocal, timezone, out var inicioUtc))
            return Result<ExcecaoResumo>.Fail(AvailabilityErrors.InicioLocalInvalido);
        if (!TryConvertLocal(command.FimLocal, timezone, out var fimUtc))
            return Result<ExcecaoResumo>.Fail(AvailabilityErrors.FimLocalInvalido);
        if (fimUtc <= inicioUtc)
            return Result<ExcecaoResumo>.Fail(AvailabilityErrors.PeriodoInvalidoExcecao);

        var agora = timeProvider.GetUtcNow();
        if (fimUtc <= agora)
            return Result<ExcecaoResumo>.Fail(AvailabilityErrors.ExcecaoNoPassado);

        var sobreposicoes = await exceptionRepository.ListOverlappingAsync(
            command.ProfessionalId, inicioUtc, fimUtc, cancellationToken);
        if (sobreposicoes.Count > 0)
            return Result<ExcecaoResumo>.Fail(AvailabilityErrors.ExcecaoSobreposta);

        var consultas = await appointmentsReader.ListOverlappingAsync(
            command.ProfessionalId, inicioUtc, fimUtc, cancellationToken);
        if (consultas.Count > 0)
            return Result<ExcecaoResumo>.Fail(AvailabilityErrors.PeriodoComConsultas);

        var excecao = AvailabilityException.Create(
            Guid.CreateVersion7(), command.ProfessionalId, command.Tipo,
            inicioUtc, fimUtc, command.Motivo, agora);
        await exceptionRepository.AddAsync(excecao, cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<ExcecaoResumo>.Fail([.. commit.Errors]);

        return Result<ExcecaoResumo>.Ok(ObterMinhaDisponibilidade.ParaResumo(excecao));
    }

    /// <summary>Relógio local → instante UTC no fuso; o instante que não existe (salto de verão) não converte.</summary>
    private static bool TryConvertLocal(DateTime local, TimeZoneInfo timezone, out DateTimeOffset utc)
    {
        if (timezone.IsInvalidTime(local))
        {
            utc = default;
            return false;
        }

        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        // O banco guarda o instante em UTC: o DateTimeOffset sai normalizado (offset zero),
        // nunca com o offset do fuso — o Npgsql recusa os dois formatos misturados.
        utc = new DateTimeOffset(unspecified, timezone.GetUtcOffset(unspecified)).ToUniversalTime();
        return true;
    }
}
