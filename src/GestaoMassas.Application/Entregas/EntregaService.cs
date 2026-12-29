using System.Linq.Expressions;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Entregas;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Entregas;

/// <summary>Entregas e vendas de balcão. Pedido, entrega e estoque mudam juntos, em uma única transação.</summary>
public class EntregaService(
    IAppDbContext db, OperacaoUnica operacaoUnica, Calendario calendario, PedidoService pedidos, EstoqueService estoque)
{
    private static readonly Expression<Func<Entrega, EntregaResponse>> ParaResponse =
        x => new EntregaResponse(
            x.Id, x.PedidoId, x.Pedido.Tipo,
            x.Pedido.Cliente != null ? x.Pedido.Cliente.Nome : x.Pedido.IdentificacaoComprador ?? PedidoService.SemNome,
            x.DataEntrega, x.Status, x.Observacao, x.CriadoEm, x.EstornadaEm, x.MotivoEstorno,
            x.Itens
                .OrderBy(i => i.PedidoItem.Produto.PesoGramas).ThenBy(i => i.PedidoItem.ProdutoId)
                .Select(i => new QuantidadeResponse(i.PedidoItem.ProdutoId, i.PedidoItem.Produto.Nome, i.Quantidade))
                .ToList());

    public Task<List<EntregaResponse>> ListarDoPedidoAsync(int pedidoId, CancellationToken cancellationToken) =>
        db.Entregas.AsNoTracking().Where(x => x.PedidoId == pedidoId)
            .OrderBy(x => x.DataEntrega).ThenBy(x => x.Id)
            .Select(ParaResponse).ToListAsync(cancellationToken);

    private Task<EntregaResponse> ObterAsync(int id, CancellationToken cancellationToken) =>
        db.Entregas.AsNoTracking().Where(x => x.Id == id).Select(ParaResponse).SingleAsync(cancellationToken);

    /// <summary>Pedidos que ficam sem rolos se esta saída for feita. Só avisa: nada é gravado nem reservado.</summary>
    public async Task<List<PedidoAfetadoResponse>> AvaliarAsync(
        AvaliarSaidaRequest dados, CancellationToken cancellationToken)
    {
        var saida = ConsultaDePlanejamentos.ParaQuantidades(dados.Itens);
        var cenario = await Cenario.CarregarAsync(db, calendario.Hoje, cancellationToken);
        var depois = cenario with
        {
            Estoque = Retirar(cenario.Estoque),
            Pedidos = cenario.Pedidos
                .Select(x => x.Id == dados.PedidoId ? x with { Saldos = Retirar(x.Saldos) } : x).ToList()
        };

        return ConsultaDePlanejamentos.ParaPrejudicados(
            cenario, cenario.CoberturaGeral(), depois.CoberturaGeral());

        Dictionary<int, int> Retirar(IReadOnlyDictionary<int, int> quantidades) =>
            quantidades.ToDictionary(x => x.Key, x => Math.Max(0, x.Value - saida.GetValueOrDefault(x.Key)));
    }

    public async Task<EntregaResponse> RegistrarAsync(
        int pedidoId, RegistrarEntregaRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        var id = await operacaoUnica.ExecutarAsync(
            "RegistroDeEntrega", dados.Chave!.Value, new { pedidoId, dados }, usuarioId, async () =>
            {
                var pedido = await pedidos.CarregarAsync(pedidoId, dados.Versao!.Value, cancellationToken);

                return await GravarAsync(pedido, dados.Data!.Value,
                    ConsultaDePlanejamentos.ParaQuantidades(dados.Itens), dados.Observacao,
                    OrigemMovimentacao.Entrega, usuarioId, cancellationToken);
            }, cancellationToken);

        return await ObterAsync(id, cancellationToken);
    }

    /// <summary>Cria o pedido, a entrega e a saída do estoque de uma só vez.</summary>
    public async Task<EntregaResponse> VenderNoBalcaoAsync(
        VenderNoBalcaoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        var id = await operacaoUnica.ExecutarAsync(
            "VendaDeBalcao", dados.Chave!.Value, dados, usuarioId, async () =>
            {
                var itens = PedidoService.ParaItens(dados.Itens);
                await pedidos.ExigirProdutosAtivosAsync(itens.ConvertAll(x => x.ProdutoId), cancellationToken);

                var pedido = Pedido.DeBalcao(dados.Comprador, calendario.Hoje, itens, usuarioId);
                db.Pedidos.Add(pedido);

                return await GravarAsync(pedido, calendario.Hoje,
                    itens.ToDictionary(x => x.ProdutoId, x => x.Quantidade), null,
                    OrigemMovimentacao.VendaBalcao, usuarioId, cancellationToken);
            }, cancellationToken);

        return await ObterAsync(id, cancellationToken);
    }

    private async Task<int> GravarAsync(Pedido pedido, DateOnly data, Dictionary<int, int> quantidades,
        string? observacao, OrigemMovimentacao origem, int usuarioId, CancellationToken cancellationToken)
    {
        var entrega = new Entrega(pedido, data, quantidades, observacao, calendario.Hoje, usuarioId);
        await ExigirEstoqueAsync(quantidades, cancellationToken);

        // Gera os números da entrega e, no balcão, do pedido.
        db.Entregas.Add(entrega);
        await db.SaveChangesAsync(cancellationToken);

        var motivo = origem == OrigemMovimentacao.VendaBalcao
            ? $"Venda de balcão nº {pedido.Id}"
            : $"Entrega do pedido nº {pedido.Id}";
        await MovimentarAsync(entrega.Id, quantidades, origem, motivo, usuarioId, cancellationToken);

        return entrega.Id;
    }

    /// <summary>Devolve os rolos ao estoque. O pedido volta a ter saldo; a venda de balcão é cancelada.</summary>
    public async Task<EntregaResponse> EstornarAsync(
        int id, EstornarEntregaRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        await db.ExecutarComTravaAsync(async () =>
        {
            var entrega = await db.Entregas
                .Include(x => x.Itens).Include(x => x.Pedido).ThenInclude(x => x.Itens)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new RegistroNaoEncontradoException("Entrega não encontrada.");
            var pedido = entrega.Pedido;

            entrega.Estornar(dados.Motivo, usuarioId);

            if (await db.Planejamentos.AnyAsync(x => x.Status == StatusPlanejamento.Confirmado
                    && x.Pedidos.Any(p => p.PedidoId == pedido.Id), cancellationToken))
                pedido.EntrarEmProducao();

            await MovimentarAsync(id, entrega.Itens.ToDictionary(x => x.PedidoItem.ProdutoId, x => x.Quantidade),
                pedido.Tipo == TipoPedido.Balcao
                    ? OrigemMovimentacao.EstornoVendaBalcao
                    : OrigemMovimentacao.EstornoEntrega,
                dados.Motivo, usuarioId, cancellationToken);
            return id;
        }, cancellationToken);

        return await ObterAsync(id, cancellationToken);
    }

    private async Task MovimentarAsync(int entregaId, Dictionary<int, int> quantidades, OrigemMovimentacao origem,
        string motivo, int usuarioId, CancellationToken cancellationToken)
    {
        foreach (var (produto, quantidade) in quantidades)
            await estoque.MovimentarAsync(
                produto, origem, quantidade, motivo, usuarioId, null, entregaId, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>O saldo do estoque também recusa. Aqui a mensagem diz qual produto falta.</summary>
    private async Task ExigirEstoqueAsync(Dictionary<int, int> quantidades, CancellationToken cancellationToken)
    {
        var produtos = await db.Produtos.Where(x => quantidades.Keys.Contains(x.Id))
            .OrderBy(x => x.PesoGramas)
            .Select(x => new
            {
                x.Id, x.Nome,
                Estoque = db.EstoqueSaldos.Where(s => s.ProdutoId == x.Id).Sum(s => s.Quantidade)
            })
            .ToListAsync(cancellationToken);

        if (produtos.Find(x => x.Estoque < quantidades[x.Id]) is { } falta)
            throw new RegraNegocioException(
                $"Não há estoque suficiente de {falta.Nome}: você informou {quantidades[falta.Id]} e há {falta.Estoque}.");
    }
}
