using System.Security.Claims;
using GestaoMassas.Application.Configuracoes;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/configuracao")]
public class ConfiguracaoController(ConfiguracaoService service) : ControllerBase
{
    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public Task<ConfiguracaoResponse> Obter(CancellationToken cancellationToken) =>
        service.ObterAsync(cancellationToken);

    [HttpPut]
    public Task<ConfiguracaoResponse> Atualizar(ConfiguracaoRequest dados, CancellationToken cancellationToken) =>
        service.AtualizarAsync(dados, UsuarioId, cancellationToken);
}
