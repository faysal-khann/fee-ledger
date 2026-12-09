using Domain;
using Npgsql;

namespace Api;

public static class ApiErrors
{
    public static void UseApiErrors(this WebApplication app) => app.Use(async (context, next) =>
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            var (status, message) = ex switch
            {
                RuleException e => (e.Kind switch
                {
                    ErrorKind.Invalid => 400,
                    ErrorKind.NotFound => 404,
                    ErrorKind.Conflict => 409,
                    ErrorKind.NotAllowed => 422,
                    _ => 400
                }, e.Message),
                BadHttpRequestException => (400, "The request is not valid. Check the values you entered."),
                NpgsqlException => (503, "The database is not available. Try again shortly."),
                _ => (500, "Something went wrong on the server.")
            };
            if (status >= 500) app.Logger.LogError(ex, "Request failed");
            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new { error = message });
        }
    });
}