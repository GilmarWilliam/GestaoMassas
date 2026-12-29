using GestaoMassas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoMassas.Infrastructure.Persistencia;

public static class InicializadorDoBanco
{
    /// <summary>
    /// Aplica as migrations, se <c>Banco:AplicarMigrations</c> estiver ligado, e cria o usuário inicial.
    /// </summary>
    public static async Task InicializarBancoAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();

        if (scope.ServiceProvider.GetRequiredService<IConfiguration>().GetValue<bool>("Banco:AplicarMigrations"))
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();

        await scope.ServiceProvider.GetRequiredService<CriadorDoUsuarioInicial>().ExecutarAsync();
    }
}
