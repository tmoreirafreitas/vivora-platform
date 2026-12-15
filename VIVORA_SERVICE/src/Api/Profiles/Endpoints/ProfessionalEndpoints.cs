using FluentValidation;
using Microsoft.AspNetCore.RateLimiting;
using Vivora.Api.Errors;
using Vivora.Api.Identity.Endpoints;
using Vivora.Api.Identity.Responses;
using Vivora.Api.Profiles.Requests;
using Vivora.Api.Profiles.Responses;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Profiles.Commands;
using Vivora.Application.Profiles.UseCases;

namespace Vivora.Api.Profiles.Endpoints;

/// <summary>
/// Endpoints do profissional (HU-003): finos pela regra R5 do ADR-0001 — a borda valida
/// formato (FluentValidation), delega a regra ao caso de uso de Profiles e converte a falha
/// pelo conversor único (ADR-0008 regra 6). A sessão emitida segue o mesmo contrato da HU-002:
/// access JWT no corpo e refresh opaco só no cookie HttpOnly (D11/SEG-A06) — o cookie é
/// gravado pelo mesmo ponto único dos endpoints de identidade.
/// </summary>
public static class ProfessionalEndpoints
{
    public const string CadastroProfissionalPath = "/api/profissionais";
    public const string CredenciamentoAtualPath = "/api/profissionais/credenciamento-atual";
    public const string ReenviarCredenciamentoPath = "/api/profissionais/meu-credenciamento/reenviar";
    public const string MeuPerfilPath = "/api/profissionais/meu-perfil";
    public const string PerfilPublicoPath = "/api/profissionais/{id:guid}/perfil-publico";
    public const string BuscaProfissionaisPath = "/api/profissionais/busca";

    /// <summary>Política de papel do profissional (ADR-0007 item 7a), registrada no Program.</summary>
    public const string ProfissionalPolicyName = "papel-profissional";

    /// <summary>Claim sub do access JWT — preservada como emitida (MapInboundClaims=false).</summary>
    private const string SubClaimType = "sub";

    private const string TokenTypeBearer = "Bearer";

    public static void MapProfessionalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(CadastroProfissionalPath, CadastrarProfissionalAsync)
            .RequireRateLimiting(Vivora.Api.Security.AuthRateLimiting.IpPolicyName);

        // AC4: status do próprio credenciamento — só papel profissional (ADR-0007 item 7a);
        // o recurso é sempre o dono do access JWT, nunca um parâmetro.
        endpoints.MapGet(CredenciamentoAtualPath, ObterCredenciamentoAtualAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-005 AC4: corrigir e reenviar o próprio credenciamento rejeitado — só o dono.
        endpoints.MapPost(ReenviarCredenciamentoPath, ReenviarCredenciamentoAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-004: perfil editável do dono — só papel profissional; o recurso é o sub do JWT.
        endpoints.MapGet(MeuPerfilPath, ObterMeuPerfilAsync)
            .RequireAuthorization(ProfissionalPolicyName);
        endpoints.MapPut(MeuPerfilPath, SalvarMeuPerfilAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-004 AC2/AC3: visão pública — anônima de propósito (o paciente/visitante abre
        // sem sessão); o caso de uso só serve o perfil publicado e o resto sai como o
        // mesmo 404 do inexistente.
        endpoints.MapGet(PerfilPublicoPath, ObterPerfilPublicoAsync);

        // HU-006 AC5: busca pública por especialidade — anônima de propósito (vitrine do
        // paciente/visitante; o login só será exigido ao agendar, HU-008). Sem
        // especialidade, o caso de uso responde o erro tipado sem consultar.
        endpoints.MapGet(BuscaProfissionaisPath, BuscarProfissionaisAsync);
    }

    /// <summary>
    /// AC4: devolve o credenciamento vigente do profissional do access JWT — a área dele
    /// exibe o "pendente de validação" a partir daqui, sem acoplar a sessão de Identity.
    /// </summary>
    private static async Task<IResult> ObterCredenciamentoAtualAsync(
        HttpContext httpContext,
        ObterMeuCredenciamento obter,
        CancellationToken cancellationToken)
    {
        var assunto = httpContext.User.FindFirst(SubClaimType)?.Value;
        if (!Guid.TryParse(assunto, out var profissionalId))
            return ResultProblemConverter.ToProblem([IdentityErrors.SessaoInvalida]);

        var resultado = await obter.ExecuteAsync(profissionalId, cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var credenciamento = resultado.Value;
        return Results.Json(new CredenciamentoAtualResponse(
            credenciamento.StatusCredenciamento,
            credenciamento.NomeConselho,
            credenciamento.RegistroConselho,
            credenciamento.EnviadoEm,
            credenciamento.MotivoRejeicao));
    }

    /// <summary>
    /// HU-005 AC4: reenviar o próprio credenciamento rejeitado com conselho e registro
    /// corrigidos — o cadastro volta a pending e à fila do administrador; o recurso é sempre
    /// o sub do JWT, nunca um parâmetro.
    /// </summary>
    private static async Task<IResult> ReenviarCredenciamentoAsync(
        ReenviarCredenciamentoRequest pedido,
        IValidator<ReenviarCredenciamentoRequest> validator,
        ReenviarMeuCredenciamento reenviar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        var assunto = httpContext.User.FindFirst(SubClaimType)?.Value;
        if (!Guid.TryParse(assunto, out var profissionalId))
            return ResultProblemConverter.ToProblem([IdentityErrors.SessaoInvalida]);

        var resultado = await reenviar.ExecuteAsync(
            new ReenviarMeuCredenciamentoCommand(
                profissionalId,
                pedido.NomeConselho!,
                pedido.RegistroConselho!),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var credenciamento = resultado.Value;
        return Results.Json(new CredenciamentoAtualResponse(
            credenciamento.StatusCredenciamento,
            credenciamento.NomeConselho,
            credenciamento.RegistroConselho,
            credenciamento.EnviadoEm,
            credenciamento.MotivoRejeicao));
    }

    /// <summary>
    /// HU-004 AC1/AC5: perfil editável do profissional do access JWT — a área dele carrega
    /// especialidades, local e a situação de publicação daqui, sem tocar na sessão.
    /// </summary>
    private static async Task<IResult> ObterMeuPerfilAsync(
        HttpContext httpContext,
        ObterMeuPerfil obter,
        CancellationToken cancellationToken)
    {
        var assunto = httpContext.User.FindFirst(SubClaimType)?.Value;
        if (!Guid.TryParse(assunto, out var profissionalId))
            return ResultProblemConverter.ToProblem([IdentityErrors.SessaoInvalida]);

        var resultado = await obter.ExecuteAsync(profissionalId, cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        return Results.Json(ParaResponse(resultado.Value));
    }

    /// <summary>
    /// HU-004 AC1/AC4: salvar o próprio perfil (especialidades + local único) — a borda
    /// valida formato, o caso de uso aplica a substituição completa e devolve o perfil já
    /// relido; a edição de perfil publicado vale imediatamente, sem nova validação.
    /// </summary>
    private static async Task<IResult> SalvarMeuPerfilAsync(
        SalvarMeuPerfilRequest pedido,
        IValidator<SalvarMeuPerfilRequest> validator,
        SalvarMeuPerfil salvar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        var assunto = httpContext.User.FindFirst(SubClaimType)?.Value;
        if (!Guid.TryParse(assunto, out var profissionalId))
            return ResultProblemConverter.ToProblem([IdentityErrors.SessaoInvalida]);

        var resultado = await salvar.ExecuteAsync(
            new SalvarMeuPerfilCommand(
                profissionalId,
                pedido.Especialidades!,
                pedido.Endereco,
                pedido.Cidade!,
                pedido.Regiao),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        return Results.Json(ParaResponse(resultado.Value));
    }

    private static MeuPerfilResponse ParaResponse(
        Vivora.Application.Profiles.Responses.MeuPerfilResumo perfil) =>
        new(
            perfil.Nome,
            perfil.StatusCredenciamento,
            perfil.PerfilCompleto,
            perfil.Publicado,
            perfil.Especialidades.Select(ParaResponse).ToList(),
            perfil.Local is null ? null : ParaResponse(perfil.Local));

    /// <summary>
    /// HU-004 AC2/AC3: visão pública do profissional — rota anônima; não publicado (ou
    /// inexistente) devolve o 404 tipado único do caso de uso.
    /// </summary>
    private static async Task<IResult> ObterPerfilPublicoAsync(
        Guid id,
        ObterPerfilPublico obter,
        CancellationToken cancellationToken)
    {
        var resultado = await obter.ExecuteAsync(id, cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var perfil = resultado.Value;
        return Results.Json(new PerfilPublicoResponse(
            perfil.Nome,
            perfil.Especialidades.Select(ParaResponse).ToList(),
            ParaResponse(perfil.Local)));
    }

    /// <summary>
    /// HU-006 AC1: busca pública por especialidade obrigatória, paginada (Premissa V:
    /// padrão 10, máximo 100) — só profissionais publicados, em nome A–Z. Resultado
    /// vazio é página vazia válida (AC6), não erro.
    /// </summary>
    private static async Task<IResult> BuscarProfissionaisAsync(
        Guid? especialidadeId,
        string? localidade,
        int? pagina,
        int? tamanhoPagina,
        BuscarProfissionais buscar,
        CancellationToken cancellationToken)
    {
        var resultado = await buscar.ExecuteAsync(
            especialidadeId,
            localidade,
            pagina ?? 1,
            tamanhoPagina ?? BuscarProfissionais.DefaultPageSize,
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var paginaResultados = resultado.Value;
        return Results.Json(new PaginaProfissionaisEncontradosResponse(
            paginaResultados.Select(ParaResponse).ToList(),
            paginaResultados.PageNumber,
            paginaResultados.PageSize,
            paginaResultados.TotalCount,
            paginaResultados.TotalPages,
            paginaResultados.HasNextPage,
            paginaResultados.HasPreviousPage));
    }

    private static ProfissionalEncontradoResponse ParaResponse(
        Vivora.Application.Profiles.Responses.ProfissionalEncontradoResumo profissional) =>
        new(
            profissional.ProfissionalId,
            profissional.Nome,
            profissional.Especialidades.Select(ParaResponse).ToList(),
            ParaResponse(profissional.Local));

    private static EspecialidadeVinculadaResponse ParaResponse(
        Vivora.Application.Profiles.Responses.EspecialidadeVinculadaResumo especialidade) =>
        new(especialidade.Id, especialidade.Codigo, especialidade.Nome);

    private static LocalAtendimentoResponse ParaResponse(
        Vivora.Application.Profiles.Responses.LocalAtendimentoResumo local) =>
        new(local.Endereco, local.Cidade, local.Regiao);

    /// <summary>
    /// AC1–AC3: cadastro de profissional com sessão imediata — 201 com a sessão no corpo e o
    /// refresh em cookie; a conta nasce pendente de validação (HU-005), sem confirmação de
    /// e-mail. Entrada incompleta ou especialidade fora do catálogo ativo é recusada sem
    /// gravar conta; e-mail duplicado devolve o 409 tipado da HU-002.
    /// </summary>
    private static async Task<IResult> CadastrarProfissionalAsync(
        CadastroProfissionalRequest pedido,
        IValidator<CadastroProfissionalRequest> validator,
        RegisterProfessional registrar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        // ADR-0008 regra 4: validação de entrada entra no mecanismo canônico de Result.
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        var resultado = await registrar.ExecuteAsync(
            new RegisterProfessionalCommand(
                pedido.Nome,
                pedido.Email,
                pedido.Senha,
                pedido.NomeConselho,
                pedido.RegistroConselho,
                pedido.Especialidades!),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var sessao = resultado.Value;
        IdentityEndpoints.GravarCookieRefresh(httpContext, sessao.RefreshTokenValue, sessao.RefreshTokenExpiresAt);

        return Results.Json(
            new SessaoEmitidaResponse(
                sessao.AccessToken,
                TokenTypeBearer,
                sessao.ExpiresIn,
                new UsuarioResumo(sessao.UsuarioId, sessao.Nome, sessao.Email, sessao.Papel)),
            statusCode: StatusCodes.Status201Created);
    }
}
