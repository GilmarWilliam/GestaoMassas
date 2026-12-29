using System.Text.Json.Serialization;
using GestaoMassas.Api.Autenticacao;
using GestaoMassas.Api.Erros;
using GestaoMassas.Application;
using GestaoMassas.Infrastructure;
using GestaoMassas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddCookieDeLogin(builder.Environment);

// Toda rota exige login, exceto as marcadas explicitamente como anônimas.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeErros>();

var app = builder.Build();

app.UseExceptionHandler();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Arquivos do Angular, gerados em wwwroot pelo "npm run build".
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
    app.MapOpenApi().AllowAnonymous();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

// Rota de API inexistente responde 404; as demais são telas do Angular.
app.Map("/api/{**rota}", () => Results.NotFound()).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

await app.Services.InicializarBancoAsync();

app.Run();
