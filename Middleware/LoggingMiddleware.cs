public class LoggingMiddleware(RequestDelegate next, ILogger<LoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        // Log the incoming request
        logger.LogInformation("REQUEST:  {Method} {Path}",
            ctx.Request.Method,
            ctx.Request.Path);

        // Hand off to the next middleware in the pipeline
        await next(ctx);

        // Log the outgoing response (status code is only known after the pipeline runs)
        logger.LogInformation("RESPONSE: {Method} {Path} → {StatusCode}",
            ctx.Request.Method,
            ctx.Request.Path,
            ctx.Response.StatusCode);
    }
}
