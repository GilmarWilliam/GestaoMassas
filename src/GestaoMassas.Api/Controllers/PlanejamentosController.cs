using System.Security.Claims;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Planejamentos;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/planejamentos")]
public class PlanejamentosController(PlanejamentoService service, ConsultaDePlanejamentos consulta) : ControllerBase
{
    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public Task<ResultadoPaginado<PlanejamentoResumoResponse>> Listar(
        [FromQuery] FiltroPlanejamentos filtro, CancellationToken cancellationToken) =>
        consulta.ListarAsync(filtro, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<PlanejamentoResponse> Obter(int id, CancellationToken cancellationToken) =>
        consulta.ObterAsync(id, cancellationToken);

    [HttpGet("cobertura")]
    public Task<List<CoberturaResponse>> Cobertura(CancellationToken cancellationToken) =>
        consulta.CoberturaAsync(cancellationToken);

    [HttpGet("simulacao")]
    public Task<SimulacaoResponse> Simular([FromQuery] FiltroSimulacao filtro, CancellationToken cancellationToken) =>
        consulta.SimularAsync(filtro, cancellationToken);

    /// <summary>É POST por causa do tamanho dos dados. Não grava nada.</summary>
    [HttpPost("avaliacao")]
    public Task<AvaliacaoResponse> Avaliar(AvaliarRequest dados, CancellationToken cancellationToken) =>
        consulta.AvaliarAsync(dados, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<PlanejamentoResponse>> Confirmar(
        ConfirmarPlanejamentoRequest dados, CancellationToken cancellationToken)
    {
        var plano = await service.ConfirmarAsync(dados, UsuarioId, cancellationToken);
        return CreatedAtAction(nameof(Obter), new { id = plano.Id }, plano);
    }

    [HttpPut("{id:int}")]
    public Task<PlanejamentoResponse> Ajustar(
        int id, AjustarPlanejamentoRequest dados, CancellationToken cancellationToken) =>
        service.AjustarAsync(id, dados, cancellationToken);

    [HttpPost("{id:int}/cancelar")]
    public Task<PlanejamentoResponse> Cancelar(
        int id, VersaoPlanejamentoRequest dados, CancellationToken cancellationToken) =>
        service.CancelarAsync(id, dados.Versao!.Value, cancellationToken);

    /// <summary>Efeito de reagendar ou, sem nova data, de dispensar o dia. Não grava nada.</summary>
    [HttpGet("{id:int}/dias/{diaId:int}/avaliacao")]
    public Task<AvaliacaoResponse> AvaliarMudancaDeDia(
        int id, int diaId, [FromQuery] DateOnly? novaData, CancellationToken cancellationToken) =>
        consulta.AvaliarMudancaDeDiaAsync(id, diaId, novaData, cancellationToken);

    [HttpPost("{id:int}/dias/{diaId:int}/reagendar")]
    public Task<PlanejamentoResponse> Reagendar(
        int id, int diaId, ReagendarRequest dados, CancellationToken cancellationToken) =>
        service.ReagendarAsync(id, diaId, dados, cancellationToken);

    [HttpPost("{id:int}/dias/{diaId:int}/dispensar")]
    public Task<PlanejamentoResponse> Dispensar(
        int id, int diaId, VersaoPlanejamentoRequest dados, CancellationToken cancellationToken) =>
        service.DispensarAsync(id, diaId, dados.Versao!.Value, cancellationToken);
}
