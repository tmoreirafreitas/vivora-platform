namespace Vivora.Api.Observability;

public static class CorrelationApplicationBuilderExtensions
{
    public static IApplicationBuilder UseVivoraCorrelation(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationMiddleware>();
}
