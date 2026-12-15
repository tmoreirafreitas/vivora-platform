using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Vivora.Api.Observability;

namespace Vivora.UnitTests;

public sealed class CorrelationMiddlewareTests
{
    private const string TraceparentHeader = "traceparent";

    [Fact]
    public async Task Deve_ManterTraceIdDoChamador_QuandoRequisicaoTiverTraceparentValido()
    {
        const string traceId = "8a3f7c2d9e1b4a05b6c7d8e9f0a1b2c3";
        var context = new DefaultHttpContext();
        context.Request.Headers[TraceparentHeader] =
            $"00-{traceId}-00f067aa0ba902b7-01";

        var responseTraceparent = await RunMiddlewareAndCaptureEchoAsync(context);

        Assert.Matches(@"^00-[0-9a-f]{32}-[0-9a-f]{16}-[0-9a-f]{2}$", responseTraceparent);
        Assert.Contains($"-{traceId}-", responseTraceparent);
    }

    [Fact]
    public async Task Deve_DevolverTraceparentGerado_QuandoRequisicaoNaoTiverTraceparent()
    {
        var context = new DefaultHttpContext();

        var responseTraceparent = await RunMiddlewareAndCaptureEchoAsync(context);

        Assert.Matches(@"^00-[0-9a-f]{32}-[0-9a-f]{16}-[0-9a-f]{2}$", responseTraceparent);
    }

    /// <summary>
    /// Executa o middleware e captura o cabeçalho traceparent gravado na resposta,
    /// verificando que é o mesmo rastro visível ao pipeline durante a requisição.
    /// </summary>
    private static async Task<string> RunMiddlewareAndCaptureEchoAsync(DefaultHttpContext context)
    {
        string? currentTraceparent = null;
        var middleware = new CorrelationMiddleware(
            _ =>
            {
                currentTraceparent = Activity.Current?.Id;
                return Task.CompletedTask;
            },
            NullLogger<CorrelationMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.NotNull(currentTraceparent);
        Assert.Equal(currentTraceparent, context.Response.Headers[TraceparentHeader].ToString());
        return currentTraceparent!;
    }
}
