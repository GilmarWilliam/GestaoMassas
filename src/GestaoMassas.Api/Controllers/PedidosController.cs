using System.Security.Claims;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Pedidos;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/pedidos")]
public class PedidosController(PedidoService service) : ControllerBase
{
    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public Task<ResultadoPaginado<PedidoResponse>> Listar(
        [FromQuery] FiltroPedidos filtro, CancellationToken cancellationToken) =>
        service.ListarAsync(filtro, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<PedidoResponse> Obter(int id, CancellationToken cancellationToken) =>
        service.ObterAsync(id, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<PedidoResponse>> Criar(
        CriarPedidoRequest dados, CancellationToken cancellationToken)
    {
        var pedido = await service.CriarAsync(dados, UsuarioId, cancellationToken);
        return CreatedAtAction(nameof(Obter), new { id = pedido.Id }, pedido);
    }

    [HttpPut("{id:int}")]
    public Task<PedidoResponse> Atualizar(
        int id, AtualizarPedidoRequest dados, CancellationToken cancellationToken) =>
        service.AtualizarAsync(id, dados, cancellationToken);

    [HttpPost("{id:int}/confirmar")]
    public Task<PedidoResponse> Confirmar(int id, VersaoRequest dados, CancellationToken cancellationToken) =>
        service.ConfirmarAsync(id, dados.Versao!.Value, cancellationToken);

    [HttpPost("{id:int}/pronto")]
    public Task<PedidoResponse> MarcarPronto(int id, VersaoRequest dados, CancellationToken cancellationToken) =>
        service.MarcarProntoAsync(id, dados.Versao!.Value, cancellationToken);

    [HttpPost("{id:int}/encerrar")]
    public Task<PedidoResponse> EncerrarSaldo(int id, VersaoRequest dados, CancellationToken cancellationToken) =>
        service.EncerrarSaldoAsync(id, dados.Versao!.Value, cancellationToken);

    [HttpPost("{id:int}/cancelar")]
    public Task<PedidoResponse> Cancelar(int id, VersaoRequest dados, CancellationToken cancellationToken) =>
        service.CancelarAsync(id, dados.Versao!.Value, cancellationToken);
}
