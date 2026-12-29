using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Producoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Relatorios;

/// <summary>Consultas por período, com totais. O saldo atual vem do <see cref="EstoqueService"/>.</summary>
public class RelatorioService(IAppDbContext db)
{
    public async Task<RelatorioPedidosResponse> PedidosAsync(
        FiltroRelatorioPedidos filtro, CancellationToken cancellationToken)
    {
        var (de, ate) = (filtro.De!.Value, filtro.Ate!.Value);
        var consulta = PedidoService.Filtrar(db.Pedidos.AsNoTracking(), filtro.Cliente, filtro.Status);

        consulta = filtro.Por == DataDoRelatorio.Entrega
            ? consulta.Where(x => x.DataEntregaPrevista >= de && x.DataEntregaPrevista <= ate)
                .OrderBy(x => x.DataEntregaPrevista).ThenBy(x => x.Id)
            : consulta.Where(x => x.DataPedido >= de && x.DataPedido <= ate)
                .OrderBy(x => x.DataPedido).ThenBy(x => x.Id);

        var pedidos = await consulta.Select(PedidoService.ParaResponse).ToListAsync(cancellationToken);
        var ordem = await OrdemDosProdutosAsync(cancellationToken);

        return new RelatorioPedidosResponse(
            pedidos,
            pedidos.SelectMany(x => x.Itens).GroupBy(x => (x.ProdutoId, x.ProdutoNome))
                .OrderBy(x => ordem.IndexOf(x.Key.ProdutoId))
                .Select(x => new TotalPedidoResponse(
                    x.Key.ProdutoId, x.Key.ProdutoNome, x.Sum(i => i.Quantidade), x.Sum(i => i.QuantidadeEntregue),
                    x.Sum(i => i.QuantidadeCancelada), x.Sum(i => i.Saldo)))
                .ToList(),
            pedidos.Sum(x => x.ValorTotal), pedidos.Sum(x => x.ValorEfetivo));
    }

    /// <summary>Só as confirmadas: a produção estornada não aconteceu.</summary>
    public async Task<RelatorioProducaoResponse> ProducaoAsync(
        FiltroPeriodo filtro, CancellationToken cancellationToken)
    {
        var (de, ate) = (filtro.De!.Value, filtro.Ate!.Value);
        var producoes = await db.Producoes.AsNoTracking().Include(x => x.Itens)
            .Where(x => x.Status == StatusProducao.Confirmada && x.DataProducao >= de && x.DataProducao <= ate)
            .OrderBy(x => x.DataProducao)
            .ToListAsync(cancellationToken);
        var planos = await db.Planejamentos.SelectMany(x => x.Dias, (x, dia) => new { dia.Id, Plano = x.Id })
            .Where(x => producoes.Select(p => p.PlanejamentoDiaId).Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Plano, cancellationToken);
        var nomes = await db.Produtos.ToDictionaryAsync(x => x.Id, x => x.Nome, cancellationToken);
        var ordem = await OrdemDosProdutosAsync(cancellationToken);

        return new RelatorioProducaoResponse(
            producoes.ConvertAll(x => new ProducaoDoRelatorioResponse(
                x.Id, x.DataProducao, x.PlanejamentoDiaId is { } dia ? planos[dia] : null, x.PesoTotalGramas,
                x.Itens.OrderBy(i => ordem.IndexOf(i.ProdutoId))
                    .Select(i => new QuantidadeResponse(i.ProdutoId, nomes[i.ProdutoId], i.Quantidade)).ToList())),
            producoes.SelectMany(x => x.Itens).GroupBy(x => x.ProdutoId).OrderBy(x => ordem.IndexOf(x.Key))
                .Select(x => new TotalProducaoResponse(
                    x.Key, nomes[x.Key], x.Sum(i => i.Quantidade), x.Sum(i => (long)i.Quantidade * i.PesoUnitarioGramas)))
                .ToList(),
            producoes.Sum(x => (long)x.PesoTotalGramas));
    }

    public async Task<RelatorioMovimentacoesResponse> MovimentacoesAsync(
        FiltroRelatorioMovimentacoes filtro, CancellationToken cancellationToken)
    {
        // O banco grava em UTC, mas o dia do relatório é o do Brasil.
        var inicio = Calendario.InicioDoDia(filtro.De!.Value);
        var fim = Calendario.InicioDoDia(filtro.Ate!.Value.AddDays(1));
        var movimentacoes = await db.EstoqueMovimentacoes.AsNoTracking()
            .Where(x => x.DataHora >= inicio && x.DataHora < fim)
            .Where(x => filtro.ProdutoId == null || x.ProdutoId == filtro.ProdutoId)
            .OrderBy(x => x.Id)
            .Select(EstoqueService.ParaResponse)
            .ToListAsync(cancellationToken);
        var ordem = await OrdemDosProdutosAsync(cancellationToken);

        return new RelatorioMovimentacoesResponse(
            movimentacoes,
            movimentacoes.GroupBy(x => (x.ProdutoId, x.ProdutoNome)).OrderBy(x => ordem.IndexOf(x.Key.ProdutoId))
                .Select(x => new TotalMovimentacaoResponse(
                    x.Key.ProdutoId, x.Key.ProdutoNome,
                    x.Where(m => m.Tipo == TipoMovimentacao.Entrada).Sum(m => m.Quantidade),
                    x.Where(m => m.Tipo == TipoMovimentacao.Saida).Sum(m => m.Quantidade)))
                .ToList());
    }

    /// <summary>A mesma das outras telas: do mais leve ao mais pesado.</summary>
    private Task<List<int>> OrdemDosProdutosAsync(CancellationToken cancellationToken) =>
        db.Produtos.OrderBy(x => x.PesoGramas).ThenBy(x => x.Id).Select(x => x.Id).ToListAsync(cancellationToken);
}
