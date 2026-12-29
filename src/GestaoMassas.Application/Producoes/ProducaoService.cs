using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Producoes;

/// <summary>Registra e estorna produções. Produção, estoque e plano mudam juntos, em uma única transação.</summary>
public class ProducaoService(
    IAppDbContext db, OperacaoUnica operacaoUnica, Calendario calendario, ConsultaDeProducoes consulta,
    PlanejamentoService planejamentos, EstoqueService estoque)
{
    public async Task<ProducaoResponse> RegistrarAsync(
        RegistrarProducaoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        var id = await operacaoUnica.ExecutarAsync("RegistroDeProducao", dados.Chave!.Value, dados, usuarioId,
            () => GravarAsync(dados, usuarioId, cancellationToken), cancellationToken);

        return await consulta.ObterAsync(id, cancellationToken);
    }

    private async Task<int> GravarAsync(
        RegistrarProducaoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        var data = dados.Data!.Value;

        if (await db.Producoes.AnyAsync(
                x => x.DataProducao == data && x.Status == StatusProducao.Confirmada, cancellationToken))
            throw new RegraNegocioException(
                $"Já existe produção registrada em {data:dd/MM/yyyy}. Só pode haver uma por dia.");

        var outroPlano = await ObterPlanoAsync(
            x => x.Status == StatusPlanejamentoDia.Previsto && x.DataPrevista == data && x.Id != dados.DiaId,
            cancellationToken);
        ExigirDestinoDoOutroDia(dados, data, outroPlano);

        var plano = dados.DiaId is null
            ? null
            : await ObterPlanoAsync(x => x.Id == dados.DiaId, cancellationToken)
                ?? throw new RegraNegocioException("Este dia não está mais previsto no plano.");
        var produtos = await ObterProdutosAsync(plano, cancellationToken);
        var quantidades = ConsultaDePlanejamentos.ParaQuantidades(dados.Itens);
        var capacidade = plano?.CapacidadeDiaGramas
            ?? (await db.Configuracoes.AsNoTracking().SingleAsync(cancellationToken)).CapacidadeDiaGramas;

        var producao = new Producao(
            data, dados.DiaId, capacidade, quantidades, produtos, dados.Observacao, calendario.Hoje, usuarioId);
        db.Producoes.Add(producao);
        plano?.Realizar(dados.DiaId!.Value, quantidades.Keys.Select(x => produtos[x]));

        // Libera a data do dia realizado antes que outro dia a ocupe, e gera o número da produção.
        await db.SaveChangesAsync(cancellationToken);

        foreach (var (produto, quantidade) in quantidades)
            await estoque.MovimentarAsync(produto, OrigemMovimentacao.Producao, quantidade,
                $"Produção de {data:dd/MM/yyyy}", usuarioId, producao.Id, null, cancellationToken);

        if (outroPlano is not null)
        {
            var novaData = dados.NovaDataDoOutroDia!.Value;
            await planejamentos.ExigirDatasLivresAsync([novaData], outroPlano.Id, cancellationToken);
            outroPlano.Reagendar(
                outroPlano.Previstos.Single(x => x.DataPrevista == data).Id, novaData, calendario.Hoje);
        }

        if (dados.Redistribuicao is { } redistribuicao)
            plano!.Redistribuir(
                redistribuicao.ToDictionary(x => x.DiaId!.Value,
                    IReadOnlyDictionary<int, int> (x) => ConsultaDePlanejamentos.ParaQuantidades(x.Itens)),
                produtos, await db.ProduzidoAsync(plano, cancellationToken));

        await db.SaveChangesAsync(cancellationToken);

        if (plano is not null)
            await planejamentos.LiberarPedidosAsync(plano, cancellationToken);

        return producao.Id;
    }

    private static void ExigirDestinoDoOutroDia(
        RegistrarProducaoRequest dados, DateOnly data, Planejamento? outroPlano)
    {
        if (outroPlano is null)
            return;

        if (dados.DiaId is null)
            throw new RegraNegocioException(
                $"Há produção planejada para {data:dd/MM/yyyy} no plano nº {outroPlano.Id}. Registre-a como a desse plano.");

        if (dados.NovaDataDoOutroDia is null)
            throw new RegraNegocioException(
                $"O dia {data:dd/MM/yyyy} estava reservado para outra produção planejada. Informe a nova data dela.");
    }

    /// <summary>Devolve os rolos do estoque e, se o plano ainda vale, volta o dia para Previsto.</summary>
    public async Task<ProducaoResponse> EstornarAsync(
        int id, EstornarProducaoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        await db.ExecutarComTravaAsync(async () =>
        {
            var producao = await db.Producoes.Include(x => x.Itens)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new RegistroNaoEncontradoException("Produção não encontrada.");

            producao.Estornar(dados.Motivo, usuarioId);
            await ExigirEstoqueAsync(producao, cancellationToken);

            foreach (var item in producao.Itens)
                await estoque.MovimentarAsync(item.ProdutoId, OrigemMovimentacao.EstornoProducao, item.Quantidade,
                    dados.Motivo, usuarioId, id, null, cancellationToken);

            await db.SaveChangesAsync(cancellationToken);

            if (producao.PlanejamentoDiaId is { } diaId)
                await DesfazerDiaAsync(producao, diaId, dados.NovaData, cancellationToken);

            return id;
        }, cancellationToken);

        return await consulta.ObterAsync(id, cancellationToken);
    }

    private async Task DesfazerDiaAsync(
        Producao producao, int diaId, DateOnly? novaData, CancellationToken cancellationToken)
    {
        var plano = (await ObterPlanoAsync(x => x.Id == diaId, cancellationToken))!;
        var data = novaData ?? plano.Dias.Single(x => x.Id == diaId).DataPrevista;

        if (plano.ReabreNoEstorno)
        {
            if (novaData is null && (data < calendario.Hoje
                    || await consulta.OcupadaAsync(data, producao.Id, cancellationToken)))
                throw new RegraNegocioException(
                    "O dia volta para o plano, mas a data original não está mais disponível. Informe a nova data.");

            await planejamentos.ExigirDatasLivresAsync([data], plano.Id, cancellationToken);
        }

        plano.DesfazerRealizacao(diaId, data, calendario.Hoje);

        if (plano.Status == StatusPlanejamento.Confirmado)
            await planejamentos.MarcarEmProducaoAsync(
                plano.Pedidos.Select(x => x.PedidoId).ToHashSet(), cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        await planejamentos.LiberarPedidosAsync(plano, cancellationToken);
    }

    private async Task ExigirEstoqueAsync(Producao producao, CancellationToken cancellationToken)
    {
        var ids = producao.Itens.Select(x => x.ProdutoId).ToList();
        var saldos = await db.EstoqueSaldos.AsNoTracking().Where(x => ids.Contains(x.ProdutoId))
            .ToDictionaryAsync(x => x.ProdutoId, x => x.Quantidade, cancellationToken);

        if (producao.Itens.FirstOrDefault(x => saldos.GetValueOrDefault(x.ProdutoId) < x.Quantidade) is not { } item)
            return;

        var nome = await db.Produtos.Where(x => x.Id == item.ProdutoId).Select(x => x.Nome)
            .SingleAsync(cancellationToken);
        throw new RegraNegocioException(
            $"Não é possível estornar: esta produção colocou {item.Quantidade} de {nome} no estoque, e só restam {saldos.GetValueOrDefault(item.ProdutoId)}.");
    }

    private async Task<Planejamento?> ObterPlanoAsync(
        System.Linq.Expressions.Expression<Func<PlanejamentoDia, bool>> dia, CancellationToken cancellationToken)
    {
        var id = await db.Planejamentos.SelectMany(x => x.Dias).Where(dia)
            .Select(x => (int?)x.PlanejamentoId).SingleOrDefaultAsync(cancellationToken);

        return id is null ? null : await planejamentos.CarregarAsync(id.Value, cancellationToken);
    }

    /// <summary>Podem ser produzidos os produtos ativos e os que já estavam no plano.</summary>
    private async Task<Dictionary<int, ProdutoDoCalculo>> ObterProdutosAsync(
        Planejamento? plano, CancellationToken cancellationToken)
    {
        var doPlano = plano?.Itens.Select(x => x.ProdutoId).ToList() ?? [];

        return await db.Produtos.AsNoTracking().Where(x => x.Ativo || doPlano.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => new ProdutoDoCalculo(x.Id, x.PesoGramas, x.EstoqueSeguranca),
                cancellationToken);
    }
}
