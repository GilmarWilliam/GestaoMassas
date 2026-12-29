using GestaoMassas.Application.Comum;
using GestaoMassas.Infrastructure.Identidade;
using GestaoMassas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoMassas.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            var conexao = provider.GetRequiredService<IConfiguration>().GetConnectionString("Padrao");

            if (string.IsNullOrWhiteSpace(conexao))
                throw new InvalidOperationException("A connection string 'Padrao' não foi configurada.");

            // Uma consulta por lista: evita multiplicar linhas ao carregar pedidos e planos com seus itens.
            options.UseNpgsql(conexao, npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
        });

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("banco");

        services.AddDataProtection()
            .SetApplicationName("GestaoMassas")
            .PersistKeysToDbContext<AppDbContext>();

        services.AddIdentity<Usuario, IdentityRole<int>>(options =>
            {
                // Senha longa em vez de regras de símbolos, que levam a senhas anotadas.
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager<GerenciadorDeLogin>()
            .AddDefaultTokenProviders();

        services.Configure<SecurityStampValidatorOptions>(options =>
            options.ValidationInterval = TimeSpan.FromMinutes(5));

        services.AddScoped<CriadorDoUsuarioInicial>();

        return services;
    }
}
