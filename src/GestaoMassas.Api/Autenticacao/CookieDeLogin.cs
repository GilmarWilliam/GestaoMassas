namespace GestaoMassas.Api.Autenticacao;

public static class CookieDeLogin
{
    public const string Nome = "GestaoMassas.Sessao";

    /// <remarks>
    /// HttpOnly impede a leitura por JavaScript. SameSite=Strict impede que outro site
    /// envie o cookie, o que protege contra CSRF sem precisar de token adicional.
    /// </remarks>
    public static IServiceCollection AddCookieDeLogin(this IServiceCollection services, IHostEnvironment ambiente) =>
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = Nome;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = ambiente.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;

            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;

            // É uma API: responde com o status HTTP em vez de redirecionar para uma página.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
}
