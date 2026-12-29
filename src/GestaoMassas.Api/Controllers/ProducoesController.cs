using System.Security.Claims;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Producoes;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/producoes")]
public class ProducoesController(ProducaoService service, ConsultaDeProducoes consulta) : ControllerBase
{
    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public Task<ResultadoPaginado<ProducaoResumoResponse>> Listar(
        [FromQuery] FiltroPaginado filtro, CancellationToken cancellationToken) =>
        consulta.ListarAsync(filtro, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<ProducaoResponse> Obter(int id, CancellationToken cancellationToken) =>
        consulta.ObterAsync(id, cancellationToken);

    [HttpGet("formulario")]
    public Task<FormularioDaProducaoResponse> Formulario(
        [FromQuery] DateOnly? data, CancellationToken cancellationToken) =>
        consulta.FormularioAsync(data, cancellationToken);

    [HttpGet("pedidos-cobertos")]
    public Task<List<PedidoCobertoResponse>> PedidosCobertos(CancellationToken cancellationToken) =>
        consulta.PedidosCobertosAsync(cancellationToken);

    /// <summary>É POST por causa do tamanho dos dados. Não grava nada.</summary>
    [HttpPost("avaliacao")]
    public Task<AvaliacaoDaProducaoResponse> Avaliar(
        AvaliarProducaoRequest dados, CancellationToken cancellationToken) =>
        consulta.AvaliarAsync(dados, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<ProducaoResponse>> Registrar(
        RegistrarProducaoRequest dados, CancellationToken cancellationToken)
    {
        var producao = await service.RegistrarAsync(dados, UsuarioId, cancellationToken);
        return CreatedAtAction(nameof(Obter), new { id = producao.Id }, producao);
    }

    [HttpPost("{id:int}/estornar")]
    public Task<ProducaoResponse> Estornar(
        int id, EstornarProducaoRequest dados, CancellationToken cancellationToken) =>
        service.EstornarAsync(id, dados, UsuarioId, cancellationToken);
}
