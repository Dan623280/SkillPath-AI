using System.ComponentModel.DataAnnotations;

namespace ComplaintsAPI.Infrastructure.LocalIdentity;

internal static class LocalIdentityEndpoints
{
    public const string RateLimitPolicy = "local-accounts";

    public static void MapLocalIdentity(this WebApplication app)
    {
        var routes = app.MapGroup("/api/local-auth")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicy);

        routes.MapPost("/register", RegisterAsync);
        routes.MapPost("/login", LoginAsync);
    }

    private static async Task<IResult> RegisterAsync(
        LocalCredentials input, LocalAccounts accounts, LocalAccessTokens tokens,
        HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var errors = Validate(input, minimumPasswordLength: 12);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var account = await accounts.CreateAsync(input.Email!, input.Password!, "Alumno", cancellationToken);
        return account is null
            ? Results.Problem(statusCode: StatusCodes.Status409Conflict,
                title: "Ya existe una cuenta con ese correo. Puedes iniciar sesión.")
            : Results.Json(tokens.Issue(account), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> LoginAsync(
        LocalCredentials input, LocalAccounts accounts, LocalAccessTokens tokens,
        HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var errors = Validate(input, minimumPasswordLength: 1);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var account = await accounts.AuthenticateAsync(input.Email!, input.Password!, cancellationToken);
        return account is null
            ? Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
                title: "El correo o la contraseña no son válidos.")
            : Results.Ok(tokens.Issue(account));
    }

    private static Dictionary<string, string[]> Validate(LocalCredentials input, int minimumPasswordLength)
    {
        var errors = new Dictionary<string, string[]>();
        var email = input.Email?.Trim();

        if (string.IsNullOrEmpty(email) || email.Length > 254 || !new EmailAddressAttribute().IsValid(email))
        {
            errors.Add("email", ["Escribe un correo electrónico válido."]);
        }

        if (input.Password is null || input.Password.Length < minimumPasswordLength || input.Password.Length > 128)
        {
            errors.Add("password", [minimumPasswordLength == 1
                ? "Escribe tu contraseña."
                : "Usa una contraseña de entre 12 y 128 caracteres."]);
        }

        return errors;
    }

    internal sealed record LocalCredentials(string? Email, string? Password);
}
