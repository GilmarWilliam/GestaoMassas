using GestaoMassas.Api.Autenticacao;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(SignInManager<Usuario> signInManager, UserManager<Usuario> userManager) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<UsuarioLogadoResponse>> Entrar(LoginRequest request)
    {
        var resultado = await signInManager.PasswordSignInAsync(
            request.Login, request.Senha, isPersistent: false, lockoutOnFailure: true);

        if (!resultado.Succeeded)
        {
            // Mesma resposta em todos os casos, para não revelar quais usuários existem.
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Não foi possível entrar",
                detail: "Usuário ou senha inválidos. Após várias tentativas, o acesso fica bloqueado por 15 minutos.");
        }

        var usuario = await userManager.FindByNameAsync(request.Login);
        return new UsuarioLogadoResponse(usuario!.Id, usuario.Nome);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Sair()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }

    [HttpGet("eu")]
    public async Task<ActionResult<UsuarioLogadoResponse>> ObterUsuarioLogado()
    {
        var usuario = await userManager.GetUserAsync(User);
        return usuario is null ? Unauthorized() : new UsuarioLogadoResponse(usuario.Id, usuario.Nome);
    }
}
