using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Relatorios;
using GestaoMassas.Infrastructure.Relatorios;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

/// <summary>Cada relatório tem a consulta, usada na tela, e a mesma consulta em Excel.</summary>
[ApiController]
[Route("api/relatorios")]
public class RelatoriosController(RelatorioService service, EstoqueService estoque) : ControllerBase
{
    [HttpGet("pedidos")]
    public Task<RelatorioPedidosResponse> Pedidos(
        [FromQuery] FiltroRelatorioPedidos filtro, CancellationToken cancellationToken) =>
        service.PedidosAsync(filtro, cancellationToken);

    [HttpGet("pedidos/excel")]
    public async Task<FileContentResult> PedidosEmExcel(
        [FromQuery] FiltroRelatorioPedidos filtro, CancellationToken cancellationToken) =>
        Excel(Planilhas.Pedidos(await service.PedidosAsync(filtro, cancellationToken)), "pedidos");

    [HttpGet("producao")]
    public Task<RelatorioProducaoResponse> Producao(
        [FromQuery] FiltroPeriodo filtro, CancellationToken cancellationToken) =>
        service.ProducaoAsync(filtro, cancellationToken);

    [HttpGet("producao/excel")]
    public async Task<FileContentResult> ProducaoEmExcel(
        [FromQuery] FiltroPeriodo filtro, CancellationToken cancellationToken) =>
        Excel(Planilhas.Producao(await service.ProducaoAsync(filtro, cancellationToken)), "producao");

    [HttpGet("movimentacoes")]
    public Task<RelatorioMovimentacoesResponse> Movimentacoes(
        [FromQuery] FiltroRelatorioMovimentacoes filtro, CancellationToken cancellationToken) =>
        service.MovimentacoesAsync(filtro, cancellationToken);

    [HttpGet("movimentacoes/excel")]
    public async Task<FileContentResult> MovimentacoesEmExcel(
        [FromQuery] FiltroRelatorioMovimentacoes filtro, CancellationToken cancellationToken) =>
        Excel(Planilhas.Movimentacoes(await service.MovimentacoesAsync(filtro, cancellationToken)), "movimentacoes");

    /// <summary>A tela usa a consulta de saldos do estoque.</summary>
    [HttpGet("estoque/excel")]
    public async Task<FileContentResult> EstoqueEmExcel(CancellationToken cancellationToken) =>
        Excel(Planilhas.Estoque(await estoque.ListarSaldosAsync(cancellationToken)), "estoque");

    private FileContentResult Excel(byte[] planilha, string nome) =>
        File(planilha, Planilhas.TipoDoArquivo, $"{nome}.xlsx");
}
