using FluentValidation;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Http;
using Vivora.Api.Errors;
using Vivora.Api.Security;
using Vivora.Api.Identity.Requests;
using Vivora.Api.Identity.Responses;
using Vivora.Application.Identity.Commands;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Identity.UseCases;

namespace Vivora.Api.Identity.Endpoints;

/// <summary>
/// Endpoints de identidade (ADR-0007 D11 / HU-002): finos pela regra R5 do ADR-0001 — a
/// borda valida formato (FluentValidation), delega a regra ao caso de uso e converte a
/// falha pelo conversor único (ADR-0008 regra 6). O refresh token cru só sai da borda em
/// cookie HttpOnly + Secure + SameSite=Strict com Path restrito ao caminho de sessões
/// (D11/SEG-A06): outras rotas da API não recebem o cookie.
/// </summary>
public static class IdentityEndpoints
{
    public const string CadastroPacientePath = "/api/identidade/pacientes";
    public const string SessoesPath = "/api/identidade/sessoes";
    public const string RenovacaoPath = "/api/identidade/sessoes/renovacao";
    public const string SairPath = "/api/identidade/sessoes/sair";
    public const string AtualPath = "/api/identidade/sessoes/atual";
    public const string RecuperacaoPath = "/api/identidade/recuperacao";
    public const string RedefinicaoPath = "/api/identidade/recuperacao/redefinicao";
    public const string RefreshCookieName = "vivora_refresh";

    /// <summary>Cabeçalho custom anti-CSRF (D11/SEG-A17): portão de toda mutação do cookie.</summary>
    internal const string CsrfHeaderName = "X-Vivora-CSRF";

    /// <summary>Claim sub do access JWT — preservada como emitida (MapInboundClaims=false).</summary>
    private const string SubClaimType = "sub";

    private const string TokenTypeBearer = "Bearer";

    public static void MapIdentityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // SEG-A12: o teto por IP (20/h) incide só sobre os quatro endpoints de autenticação
        // — a política nomeada entra por atributo, endpoint a endpoint.
        endpoints.MapPost(CadastroPacientePath, CadastrarPacienteAsync).RequireRateLimiting(Vivora.Api.Security.AuthRateLimiting.IpPolicyName);
        endpoints.MapPost(SessoesPath, CriarSessaoAsync).RequireRateLimiting(Vivora.Api.Security.AuthRateLimiting.IpPolicyName);

        // Sessão (D11): renovação e logout são dirigidos pelo cookie HttpOnly + cabeçalho
        // anti-CSRF (nunca exigem access válido — SEG-A09); /atual é a rota protegida por
        // JWT (SEG-A04) que sustenta o "carregando sessão" do arranque da SPA.
        endpoints.MapPost(RenovacaoPath, RenovarSessaoAsync);
        endpoints.MapPost(SairPath, EncerrarSessaoAsync);
        endpoints.MapGet(AtualPath, ObterSessaoAtualAsync).RequireAuthorization();

        // Recuperação de acesso (AC5): sem cookie e sem access — não passam pelo portão
        // anti-CSRF (mutações dirigidas por credencial, D11/SEG-A17). Também sob o teto
        // por IP da SEG-A12.
        endpoints.MapPost(RecuperacaoPath, SolicitarRecuperacaoAsync).RequireRateLimiting(Vivora.Api.Security.AuthRateLimiting.IpPolicyName);
        endpoints.MapPost(RedefinicaoPath, RedefinirSenhaAsync).RequireRateLimiting(Vivora.Api.Security.AuthRateLimiting.IpPolicyName);
    }

    /// <summary>
    /// AC1: cadastro de paciente com sessão imediata — 201 com a sessão no corpo e o
    /// refresh em cookie. Sem confirmação de e-mail (decisão de produto HU-002).
    /// </summary>
    private static async Task<IResult> CadastrarPacienteAsync(
        CadastroPacienteRequest pedido,
        IValidator<CadastroPacienteRequest> validator,
        RegisterPatient registrar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        // ADR-0008 regra 4: validação de entrada entra no mecanismo canônico de Result.
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        var resultado = await registrar.ExecuteAsync(
            new RegisterPatientCommand(pedido.Nome, pedido.Email, pedido.Senha),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var sessao = resultado.Value;
        GravarCookieRefresh(httpContext, sessao.RefreshTokenValue, sessao.RefreshTokenExpiresAt);

        return Results.Json(
            new SessaoEmitidaResponse(
                sessao.AccessToken,
                TokenTypeBearer,
                sessao.ExpiresIn,
                new UsuarioResumo(sessao.UsuarioId, sessao.Nome, sessao.Email, sessao.Papel)),
            statusCode: StatusCodes.Status201Created);
    }

    /// <summary>
    /// AC3/AC4: entrada na plataforma — credenciais corretas emitem a sessão (200 com o
    /// access JWT no corpo e o refresh em cookie); credenciais incorretas devolvem o erro
    /// genérico tipado credenciais-invalidas (422), sem revelar qual campo errou nem se a
    /// conta existe (SEG-A11 — a equalização de tempo é do caso de uso).
    /// </summary>
    private static async Task<IResult> CriarSessaoAsync(
        LoginRequest pedido,
        IValidator<LoginRequest> validator,
        Authenticate autenticar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        // ADR-0008 regra 4: validação de entrada entra no mecanismo canônico de Result.
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        var resultado = await autenticar.ExecuteAsync(
            new AuthenticateCommand(pedido.Email, pedido.Senha),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var sessao = resultado.Value;
        GravarCookieRefresh(httpContext, sessao.RefreshTokenValue, sessao.RefreshTokenExpiresAt);

        return Results.Json(
            new SessaoEmitidaResponse(
                sessao.AccessToken,
                TokenTypeBearer,
                sessao.ExpiresIn,
                new UsuarioResumo(sessao.UsuarioId, sessao.Nome, sessao.Email, sessao.Papel)));
    }

    /// <summary>
    /// Cookie do refresh (SEG-A06/D11): HttpOnly (script não lê), Secure (só transporte
    /// TLS — nunca enfraquecido em código, SEG-C06), SameSite=Strict (não atravessa
    /// origem) e Path restrito ao caminho de sessões — o cookie não trafega em outras
    /// rotas da API. A expiração acompanha a janela do token (SEG-A08).
    /// </summary>
    internal static void GravarCookieRefresh(
        HttpContext httpContext,
        string valor,
        DateTimeOffset expiraEm) =>
        httpContext.Response.Cookies.Append(RefreshCookieName, valor, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = SessoesPath,
            Expires = expiraEm,
        });

    /// <summary>
    /// D11/SEG-A17: portão anti-CSRF da borda — o cabeçalho custom precisa estar presente e
    /// preenchido; ausente ou em branco é 400 tipado ANTES de qualquer consumo de token (a
    /// tentativa negada não gasta a sessão). Transporte, não regra de negócio (R5).
    /// </summary>
    private static IResult? VerificarAntiCsrf(HttpContext httpContext) =>
        httpContext.Request.Headers.TryGetValue(CsrfHeaderName, out var valor)
        && !string.IsNullOrWhiteSpace(valor.ToString())
            ? null
            : ResultProblemConverter.ToProblem([IdentityErrors.CsrfHeaderAusente]);

    /// <summary>
    /// SEG-A06: renovação rotativa — o refresh do cookie gira (novo cookie na resposta,
    /// cadeia gravada no banco) e um novo access JWT vai no corpo. Sem access no pedido:
    /// a renovação é dirigida pela credencial de longa vida (D11).
    /// </summary>
    private static async Task<IResult> RenovarSessaoAsync(
        HttpContext httpContext,
        RefreshSession renovar,
        CancellationToken cancellationToken)
    {
        var problemaCsrf = VerificarAntiCsrf(httpContext);
        if (problemaCsrf is not null)
            return problemaCsrf;

        var resultado = await renovar.ExecuteAsync(
            LerCookieRefresh(httpContext),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var sessao = resultado.Value;
        GravarCookieRefresh(httpContext, sessao.RefreshTokenValue, sessao.RefreshTokenExpiresAt);

        return Results.Json(new SessaoEmitidaResponse(
            sessao.AccessToken,
            TokenTypeBearer,
            sessao.ExpiresIn,
            new UsuarioResumo(sessao.UsuarioId, sessao.Nome, sessao.Email, sessao.Papel)));
    }

    /// <summary>
    /// SEG-A09: logout real no servidor — revoga a sessão de refresh (funciona mesmo com o
    /// access expirado, pois usa o cookie), limpa o cookie e devolve 204 idempotente.
    /// </summary>
    private static async Task<IResult> EncerrarSessaoAsync(
        HttpContext httpContext,
        EndSession encerrar,
        CancellationToken cancellationToken)
    {
        var problemaCsrf = VerificarAntiCsrf(httpContext);
        if (problemaCsrf is not null)
            return problemaCsrf;

        var resultado = await encerrar.ExecuteAsync(
            LerCookieRefresh(httpContext),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        ExpirarCookieRefresh(httpContext);
        return Results.NoContent();
    }

    /// <summary>
    /// SEG-A04: sessão atual a partir do access JWT validado pelo JwtBearer (rotas exigem
    /// papel/claims — a autorização de recurso é do caso de uso, ADR-0007 item 7).
    /// </summary>
    private static async Task<IResult> ObterSessaoAtualAsync(
        HttpContext httpContext,
        GetCurrentSession obter,
        CancellationToken cancellationToken)
    {
        var assunto = httpContext.User.FindFirst(SubClaimType)?.Value;
        if (!Guid.TryParse(assunto, out var usuarioId))
            return ResultProblemConverter.ToProblem([IdentityErrors.SessaoInvalida]);

        var resultado = await obter.ExecuteAsync(usuarioId, cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var sessao = resultado.Value;
        return Results.Json(new UsuarioResumo(sessao.Id, sessao.Nome, sessao.Email, sessao.Papel));
    }

    /// <summary>
    /// AC5/SEG-A11: solicitação de recuperação — e-mail registrado ou não, a resposta é a
    /// MESMA (202 vazio): nenhuma dica de existência de conta e nenhum token no corpo
    /// (o link sai por e-mail — Fase 4). O caso de uso decide se emite.
    /// </summary>
    private static async Task<IResult> SolicitarRecuperacaoAsync(
        RecuperacaoRequest pedido,
        IValidator<RecuperacaoRequest> validator,
        RequestPasswordRecovery solicitar,
        CancellationToken cancellationToken)
    {
        // ADR-0008 regra 4: validação de entrada entra no mecanismo canônico de Result.
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        var resultado = await solicitar.ExecuteAsync(pedido.Email!, cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        return Results.Accepted();
    }

    /// <summary>
    /// AC5/SEG-A13/A14/A10: redefinição com token de uso único — sucesso é 204 vazio; o
    /// token consumido e as sessões revogadas ficam no banco (transação única do caso de uso).
    /// </summary>
    private static async Task<IResult> RedefinirSenhaAsync(
        RedefinicaoRequest pedido,
        IValidator<RedefinicaoRequest> validator,
        ResetPassword redefinir,
        CancellationToken cancellationToken)
    {
        // ADR-0008 regra 4: validação de entrada entra no mecanismo canônico de Result.
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        var resultado = await redefinir.ExecuteAsync(pedido.Email!, pedido.Token!, pedido.Senha!, cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        return Results.NoContent();
    }

    private static string? LerCookieRefresh(HttpContext httpContext) =>
        httpContext.Request.Cookies.TryGetValue(RefreshCookieName, out var valor) ? valor : null;

    /// <summary>Logout limpa o cookie no navegador (max-age=0) — a revogação real já foi do caso de uso.</summary>
    private static void ExpirarCookieRefresh(HttpContext httpContext) =>
        httpContext.Response.Cookies.Append(RefreshCookieName, string.Empty, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = SessoesPath,
            MaxAge = TimeSpan.Zero,
            Expires = DateTimeOffset.UtcNow.AddDays(-1),
        });
}
