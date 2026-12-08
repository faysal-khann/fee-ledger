using Npgsql;

namespace Api;

/// <summary>An error whose message is safe to show to the user.</summary>
public class ApiException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public static class Errors
{
    public static ApiException BadRequest(string message) => new(400, message);
    public static ApiException NotFound(string message) => new(404, message);

    public static string Required(string? value, string field)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) throw BadRequest($"{field} is required.");
        if (text.Length > 200) throw BadRequest($"{field} is too long.");
        return text;
    }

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
                ApiException e => (e.Status, e.Message),
                BadHttpRequestException => (400, "The request is not valid. Check the values you entered."),
                PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } => (409, "This already exists."),
                NpgsqlException => (503, "The database is not available. Try again shortly."),
                _ => (500, "Something went wrong on the server.")
            };
            if (status >= 500) app.Logger.LogError(ex, "Request failed");
            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new { error = message });
        }
    });
}