using System.Security.Claims;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Estoque;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/estoque")]
public class EstoqueController(EstoqueService service) : ControllerBase
{
    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public Task<List<SaldoResponse>> ListarSaldos(CancellationToken cancellationToken) =>
        service.ListarSaldosAsync(cancellationToken);

    [HttpGet("movimentacoes")]
    public Task<ResultadoPaginado<MovimentacaoResponse>> ListarMovimentacoes(
        [FromQuery] FiltroMovimentacoes filtro, CancellationToken cancellationToken) =>
        service.ListarMovimentacoesAsync(filtro, cancellationToken);

    [HttpPost("movimentacoes")]
    public Task<MovimentacaoResponse> Lancar(LancamentoRequest dados, CancellationToken cancellationToken) =>
        service.LancarAsync(dados, UsuarioId, cancellationToken);
}
