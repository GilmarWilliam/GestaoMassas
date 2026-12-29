using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GestaoMassas.Infrastructure.Identidade;

/// <summary>
/// Cria o primeiro usuário a partir da configuração, somente quando ainda não existe nenhum.
/// </summary>
public class CriadorDoUsuarioInicial(
    UserManager<Usuario> userManager,
    IConfiguration configuration,
    ILogger<CriadorDoUsuarioInicial> logger)
{
    public async Task ExecutarAsync(CancellationToken cancellationToken = default)
    {
        if (await userManager.Users.AnyAsync(cancellationToken))
            return;

        var login = configuration["UsuarioInicial:Login"];
        var nome = configuration["UsuarioInicial:Nome"];
        var senha = configuration["UsuarioInicial:Senha"];

        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(senha))
        {
            logger.LogWarning(
                "Não há usuários cadastrados e a seção UsuarioInicial não foi configurada. Ninguém conseguirá entrar.");
            return;
        }

        var usuario = new Usuario
        {
            UserName = login,
            Nome = string.IsNullOrWhiteSpace(nome) ? login : nome
        };

        var resultado = await userManager.CreateAsync(usuario, senha);

        if (!resultado.Succeeded)
        {
            throw new InvalidOperationException(
                "Não foi possível criar o usuário inicial: " +
                string.Join(" ", resultado.Errors.Select(e => e.Description)));
        }

        logger.LogInformation("Usuário inicial criado.");
    }
}
