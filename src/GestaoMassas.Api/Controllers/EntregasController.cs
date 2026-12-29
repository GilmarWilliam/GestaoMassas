using System.Security.Claims;
using GestaoMassas.Application.Entregas;
using GestaoMassas.Application.Planejamentos;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/entregas")]
public class EntregasController(EntregaService service) : ControllerBase
{
    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("/api/pedidos/{pedidoId:int}/entregas")]
    public Task<List<EntregaResponse>> ListarDoPedido(int pedidoId, CancellationToken cancellationToken) =>
        service.ListarDoPedidoAsync(pedidoId, cancellationToken);

    [HttpPost("/api/pedidos/{pedidoId:int}/entregas")]
    public Task<EntregaResponse> Registrar(
        int pedidoId, RegistrarEntregaRequest dados, CancellationToken cancellationToken) =>
        service.RegistrarAsync(pedidoId, dados, UsuarioId, cancellationToken);

    /// <summary>É POST por causa do tamanho dos dados. Não grava nada.</summary>
    [HttpPost("avaliacao")]
    public Task<List<PedidoAfetadoResponse>> Avaliar(
        AvaliarSaidaRequest dados, CancellationToken cancellationToken) =>
        service.AvaliarAsync(dados, cancellationToken);

    [HttpPost("balcao")]
    public Task<EntregaResponse> VenderNoBalcao(
        VenderNoBalcaoRequest dados, CancellationToken cancellationToken) =>
        service.VenderNoBalcaoAsync(dados, UsuarioId, cancellationToken);

    [HttpPost("{id:int}/estornar")]
    public Task<EntregaResponse> Estornar(
        int id, EstornarEntregaRequest dados, CancellationToken cancellationToken) =>
        service.EstornarAsync(id, dados, UsuarioId, cancellationToken);
}
