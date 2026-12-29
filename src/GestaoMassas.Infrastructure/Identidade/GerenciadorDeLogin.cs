using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GestaoMassas.Infrastructure.Identidade;

/// <summary>Acrescenta ao login do Identity a exigência de usuário ativo.</summary>
public class GerenciadorDeLogin(
    UserManager<Usuario> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<Usuario> claimsFactory,
    IOptions<IdentityOptions> options,
    ILogger<SignInManager<Usuario>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<Usuario> confirmation)
    : SignInManager<Usuario>(userManager, contextAccessor, claimsFactory, options, logger, schemes, confirmation)
{
    public override async Task<bool> CanSignInAsync(Usuario user) =>
        user.Ativo && await base.CanSignInAsync(user);

    // Executado periodicamente para sessões abertas: desativar o usuário encerra o acesso.
    public override async Task<Usuario?> ValidateSecurityStampAsync(System.Security.Claims.ClaimsPrincipal? principal)
    {
        var usuario = await base.ValidateSecurityStampAsync(principal);
        return usuario is { Ativo: true } ? usuario : null;
    }
}
