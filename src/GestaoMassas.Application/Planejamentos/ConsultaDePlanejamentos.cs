using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Producoes;
using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Planejamentos;

/// <summary>Simulações e consultas do planejamento. Nada aqui grava no banco.</summary>
public class ConsultaDePlanejamentos(IAppDbContext db, Calendario calendario)
{
    // Identifica, no cálculo, o plano que ainda não foi gravado.
    private const int PlanoNovo = 0;

    private Task<Cenario> CarregarAsync(CancellationToken cancellationToken) =>
        Cenario.CarregarAsync(db, calendario.Hoje, cancellationToken);

    public async Task<SimulacaoResponse> SimularAsync(FiltroSimulacao filtro, CancellationToken cancellationToken)
    {
        var cenario = await CarregarAsync(cancellationToken);
        var periodo = cenario.CalcularPeriodo(filtro.DataLimite, filtro.PlanejamentoId);
        var capacidade = periodo.CapacidadeDiaGramas;
        var minimo = CalculoDeNecessidade.DiasMinimos(periodo.Necessidades, capacidade);
        var escolhidos = Math.Max(minimo, filtro.Dias ?? minimo);
        var ocupadas = cenario.DatasOcupadas(filtro.PlanejamentoId);
        var distribuicao = Distribuir(periodo, escolhidos);
        var datas = SugestaoDeDatas.Proximas(
            escolhidos, cenario.Hoje, cenario.Configuracao.DiasDeProducao, ocupadas);
        var incluidos = periodo.Demandas.Select(x => x.PedidoId).ToHashSet();
        var agenda = cenario.Agenda(filtro.PlanejamentoId);

        return new SimulacaoResponse(
            cenario.Hoje, periodo.DataLimite, capacidade, cenario.Configuracao.DiasDeProducao.Order().ToList(),
            ocupadas.Order().ToList(),
            periodo.Necessidades.ConvertAll(x => new NecessidadeResponse(
                x.Produto.ProdutoId, cenario.NomeDoProduto(x.Produto.ProdutoId), x.Produto.PesoGramas,
                periodo.Demandas.Sum(d => d.Saldos.GetValueOrDefault(x.Produto.ProdutoId)),
                cenario.Estoque.GetValueOrDefault(x.Produto.ProdutoId),
                agenda.Sum(d => d.Quantidades.GetValueOrDefault(x.Produto.ProdutoId)),
                x.Obrigatoria, x.Produto.EstoqueSeguranca, x.Reposicao)),
            minimo, CalculoDeNecessidade.DiasParaMeta(periodo.Necessidades, capacidade), escolhidos,
            distribuicao is null,
            (distribuicao ?? []).Select((x, i) => new DiaSugeridoResponse(datas[i], ParaResponse(cenario, x))).ToList(),
            Resumir(cenario, periodo.PedidosDescobertos),
            Resumir(cenario, cenario.CoberturaGeral().Itens
                .Where(x => x.Falta > 0 && !incluidos.Contains(x.PedidoId)).Select(x => x.PedidoId).ToHashSet()),
            cenario.Planos.Any(x => x.Id != filtro.PlanejamentoId && x.Dias.Any(d => d.Atrasado(cenario.Hoje))));
    }

    /// <summary>Diz quais pedidos atrasariam e quanto da segurança seria atingido com os dias informados.</summary>
    public async Task<AvaliacaoResponse> AvaliarAsync(AvaliarRequest dados, CancellationToken cancellationToken)
    {
        var cenario = await CarregarAsync(cancellationToken);
        var periodo = cenario.CalcularPeriodo(dados.DataLimite, dados.PlanejamentoId);
        var plano = dados.PlanejamentoId ?? PlanoNovo;
        var descobertos = periodo.PedidosDescobertos;

        var demandas = periodo.Demandas.Select(x => descobertos.Contains(x.PedidoId)
            ? x with { Planos = x.Planos.Append(plano).ToHashSet() }
            : x).ToList();
        var agenda = cenario.Agenda(dados.PlanejamentoId).Concat(
            ParaDias(dados.Dias).Select(x => new DiaPlanejado(plano, int.MaxValue, x.Data, x.Quantidades)));
        var cobertura = CalculoDeCobertura.Calcular(demandas, cenario.Estoque, agenda);
        var doPlano = demandas.Where(x => x.Planos.Contains(plano)).Select(x => x.PedidoId).ToHashSet();

        return new AvaliacaoResponse(
            ParaAfetados(cenario, cobertura.Itens.Where(x =>
                doPlano.Contains(x.PedidoId) && (x.Falta > 0 || x.DiasDeAtraso > 0))),
            ParaSobras(cenario, cobertura));
    }

    /// <summary>O que muda para os pedidos se o dia for reagendado ou, sem nova data, dispensado.</summary>
    public async Task<AvaliacaoResponse> AvaliarMudancaDeDiaAsync(
        int id, int diaId, DateOnly? novaData, CancellationToken cancellationToken)
    {
        var cenario = await CarregarAsync(cancellationToken);
        var plano = cenario.PlanoEmAberto(id);
        if (plano.Previstos.All(x => x.Id != diaId))
            throw new RegistroNaoEncontradoException("Dia de produção não encontrado.");

        var cobertura = cenario.CoberturaGeral(cenario.Agenda(mudar: x =>
            (x.Id == diaId ? novaData : x.DataPrevista) is { } data
                ? new DiaProposto(data, Cenario.Quantidades(x))
                : null));

        return new AvaliacaoResponse(
            ParaPrejudicados(cenario, cenario.CoberturaGeral(), cobertura), ParaSobras(cenario, cobertura));
    }

    /// <summary>Itens que passaram a faltar ou a atrasar mais do que antes.</summary>
    internal static List<PedidoAfetadoResponse> ParaPrejudicados(Cenario cenario, Cobertura antes, Cobertura depois)
    {
        var anteriores = antes.Itens.ToDictionary(x => (x.PedidoId, x.ProdutoId));

        return ParaAfetados(cenario, depois.Itens.Where(x =>
            anteriores[(x.PedidoId, x.ProdutoId)] is var anterior
            && (x.Falta > anterior.Falta || x.DiasDeAtraso > anterior.DiasDeAtraso)));
    }

    /// <summary>De onde sai cada produto de cada pedido em aberto, por data de entrega. Não reserva nada.</summary>
    public async Task<List<CoberturaResponse>> CoberturaAsync(CancellationToken cancellationToken)
    {
        var cenario = await CarregarAsync(cancellationToken);
        return ParaCobertura(cenario, cenario.CoberturaGeral().Itens);
    }

    public async Task<ResultadoPaginado<PlanejamentoResumoResponse>> ListarAsync(
        FiltroPlanejamentos filtro, CancellationToken cancellationToken)
    {
        var pagina = await db.Planejamentos.AsNoTracking()
            .Include(x => x.Dias).ThenInclude(x => x.Itens).Include(x => x.Itens)
            .Where(x => filtro.Status == null || x.Status == filtro.Status)
            .OrderByDescending(x => x.Id)
            .PaginarAsync(filtro, cancellationToken);
        var produtos = await ProdutosAsync(cancellationToken);
        var producoes = await db.ProducoesPorDiaAsync(pagina.Itens, cancellationToken);

        return new ResultadoPaginado<PlanejamentoResumoResponse>(
            pagina.Itens.Select(x => new PlanejamentoResumoResponse(
                x.Id, x.DataLimite, x.Status, ParaDias(x, produtos, producoes),
                x.Itens.Where(i => i.QuantidadeMeta > 0).OrderBy(i => i.PesoUnitarioGramas).ThenBy(i => i.ProdutoId)
                    .Select(i => new QuantidadeResponse(i.ProdutoId, produtos[i.ProdutoId].Nome, i.QuantidadeMeta)).ToList()))
                .ToList(),
            pagina.Total, pagina.Pagina, pagina.TamanhoPagina);
    }

    public async Task<PlanejamentoResponse> ObterAsync(int id, CancellationToken cancellationToken)
    {
        var plano = await db.Planejamentos.AsNoTracking()
            .Include(x => x.Dias).ThenInclude(x => x.Itens).Include(x => x.Itens).Include(x => x.Pedidos)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new RegistroNaoEncontradoException("Planejamento não encontrado.");
        var produtos = await ProdutosAsync(cancellationToken);
        var producoes = await db.ProducoesPorDiaAsync([plano], cancellationToken);
        var produzido = ProducoesDoPlano.Somar(producoes.Values);
        var restante = plano.Restante(produzido);
        var emAberto = plano.Status == StatusPlanejamento.Confirmado;
        var cenario = emAberto ? await CarregarAsync(cancellationToken) : null;
        var agora = cenario?.CalcularPeriodo(null, id).Necessidades
            .ToDictionary(x => x.Produto.ProdutoId, x => x.Obrigatoria) ?? [];
        var porVir = cenario?.DiasPorVir(plano).SelectMany(x => x.Itens).ToLookup(x => x.ProdutoId, x => x.Quantidade);
        var pedidos = plano.Pedidos.Select(x => x.PedidoId).ToHashSet();

        return new PlanejamentoResponse(
            plano.Id, plano.DataLimite, plano.CapacidadeDiaGramas, plano.Status, plano.Observacao, plano.Versao,
            plano.PrecisaRedistribuir(produzido), ParaDias(plano, produtos, producoes),
            plano.Itens.OrderBy(x => x.PesoUnitarioGramas).ThenBy(x => x.ProdutoId)
                .Select(x => new ProdutoDoPlanoResponse(
                    x.ProdutoId, produtos[x.ProdutoId].Nome, x.QuantidadeMeta,
                    produzido.GetValueOrDefault(x.ProdutoId), restante[x.ProdutoId], porVir?[x.ProdutoId].Sum() ?? 0,
                    x.NecessidadeObrigatoria, agora.GetValueOrDefault(x.ProdutoId))).ToList(),
            cenario is null
                ? []
                : ParaCobertura(cenario, cenario.CoberturaGeral().Itens.Where(x => pedidos.Contains(x.PedidoId))));
    }

    /// <summary>Reparte a produção nos dias, ou devolve null se os pesos não permitirem fechar a capacidade.</summary>
    private static List<Dictionary<int, int>>? Distribuir(CalculoDoPeriodo periodo, int dias)
    {
        if (dias == 0)
            return [];

        var necessidades = periodo.NecessidadesPossiveis;
        var totais = SugestaoDeDistribuicao.Totais(necessidades, periodo.CapacidadeDiaGramas, dias);

        return totais is null
            ? null
            : SugestaoDeDistribuicao.PorDia(
                totais, necessidades.ToDictionary(x => x.Produto.ProdutoId, x => x.Produto.PesoGramas),
                periodo.Cobertura.Itens.Where(x => x.Falta > 0).Select(x => (x.ProdutoId, x.Falta)),
                periodo.CapacidadeDiaGramas, dias);
    }

    internal static List<DiaProposto> ParaDias(IEnumerable<DiaRequest> dias) =>
        dias.Select(x => new DiaProposto(x.Data!.Value, ParaQuantidades(x.Itens))).ToList();

    /// <summary>Descarta as quantidades zeradas, que a tela envia para os produtos não usados no dia.</summary>
    internal static Dictionary<int, int> ParaQuantidades(IEnumerable<QuantidadeRequest> itens) =>
        itens.Where(x => x.Quantidade > 0)
            .GroupBy(x => x.ProdutoId!.Value, x => x.Quantidade!.Value)
            .ToDictionary(x => x.Key, x => x.Sum());

    private List<DiaResponse> ParaDias(
        Planejamento plano, Dictionary<int, Produto> produtos, Dictionary<int, Producao> producoes) =>
        plano.Dias.OrderBy(x => x.DataPrevista).ThenBy(x => x.Id)
            .Select(x =>
            {
                var producao = producoes.GetValueOrDefault(x.Id);
                var quantidades = producao is null
                    ? x.Itens.Select(i => (i.ProdutoId, i.Quantidade))
                    : producao.Itens.Select(i => (i.ProdutoId, i.Quantidade));

                return new DiaResponse(
                    x.Id, x.DataPrevista, x.Status,
                    plano.Status == StatusPlanejamento.Confirmado && x.Atrasado(calendario.Hoje),
                    quantidades.OrderBy(i => produtos[i.ProdutoId].PesoGramas).ThenBy(i => i.ProdutoId)
                        .Select(i => new QuantidadeResponse(i.ProdutoId, produtos[i.ProdutoId].Nome, i.Quantidade))
                        .ToList(),
                    producao?.Id, producao?.DataProducao);
            })
            .ToList();

    private Task<Dictionary<int, Produto>> ProdutosAsync(CancellationToken cancellationToken) =>
        db.Produtos.AsNoTracking().ToDictionaryAsync(x => x.Id, cancellationToken);

    internal static List<QuantidadeResponse> ParaResponse(Cenario cenario, Dictionary<int, int> quantidades) =>
        quantidades.OrderBy(x => cenario.PosicaoDoProduto(x.Key))
            .Select(x => new QuantidadeResponse(x.Key, cenario.NomeDoProduto(x.Key), x.Value)).ToList();

    private static List<PedidoResumoResponse> Resumir(Cenario cenario, HashSet<int> pedidos) =>
        cenario.Pedidos.Where(x => pedidos.Contains(x.Id)).OrderBy(x => x.DataEntrega).ThenBy(x => x.Id)
            .Select(x => new PedidoResumoResponse(x.Id, x.ClienteNome, x.DataEntrega)).ToList();

    /// <summary>Mantém a ordem dos pedidos e, em cada um, põe os produtos do mais leve ao mais pesado.</summary>
    private static IEnumerable<CoberturaDoItem> Ordenar(Cenario cenario, IEnumerable<CoberturaDoItem> itens) =>
        itens.GroupBy(x => x.PedidoId).SelectMany(x => x.OrderBy(i => cenario.PosicaoDoProduto(i.ProdutoId)));

    private static List<PedidoAfetadoResponse> ParaAfetados(Cenario cenario, IEnumerable<CoberturaDoItem> itens) =>
        Ordenar(cenario, itens).Select(x => new PedidoAfetadoResponse(
            x.PedidoId, cenario.Pedido(x.PedidoId).ClienteNome, x.DataEntrega, cenario.NomeDoProduto(x.ProdutoId),
            x.Falta, x.DiasDeAtraso)).ToList();

    internal static List<SobraResponse> ParaSobras(Cenario cenario, Cobertura cobertura) =>
        cenario.Produtos.Where(x => x.Ativo)
            .Select(x => new SobraResponse(x.Id, x.Nome, cobertura.Sobra(x.Id), x.EstoqueSeguranca)).ToList();

    private static List<CoberturaResponse> ParaCobertura(Cenario cenario, IEnumerable<CoberturaDoItem> itens) =>
        Ordenar(cenario, itens).Select(x => new CoberturaResponse(
            x.PedidoId, cenario.Pedido(x.PedidoId).ClienteNome, x.DataEntrega, cenario.Pedido(x.PedidoId).Status,
            x.ProdutoId, cenario.NomeDoProduto(x.ProdutoId), x.Saldo, x.DoEstoque, x.DaProducao, x.Falta,
            x.DiasDeAtraso, x.UltimaProducao, x.Situacao)).ToList();
}
