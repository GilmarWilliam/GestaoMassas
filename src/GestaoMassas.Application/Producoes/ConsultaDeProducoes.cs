using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Producoes;

/// <summary>Consultas e avaliação da produção. Nada aqui grava no banco.</summary>
public class ConsultaDeProducoes(IAppDbContext db, Calendario calendario)
{
    private Task<Cenario> CarregarAsync(CancellationToken cancellationToken) =>
        Cenario.CarregarAsync(db, calendario.Hoje, cancellationToken);

    /// <summary>O que a tela precisa para registrar uma produção na data. Sem data, vale hoje.</summary>
    public async Task<FormularioDaProducaoResponse> FormularioAsync(
        DateOnly? data, CancellationToken cancellationToken)
    {
        var cenario = await CarregarAsync(cancellationToken);
        var dia = data ?? cenario.Hoje;
        var previstos = cenario.Planos.SelectMany(p => p.Previstos.Select(x => (Plano: p, Dia: x)))
            .OrderBy(x => x.Dia.DataPrevista).ToList();
        var nosPlanos = previstos.SelectMany(x => x.Dia.Itens).Select(x => x.ProdutoId).ToHashSet();

        return new FormularioDaProducaoResponse(
            cenario.Hoje, dia,
            await db.Producoes.Where(x => x.DataProducao == dia && x.Status == StatusProducao.Confirmada)
                .Select(x => (int?)x.Id).SingleOrDefaultAsync(cancellationToken),
            cenario.Configuracao.CapacidadeDiaGramas,
            cenario.Produtos.Where(x => x.Ativo || nosPlanos.Contains(x.Id))
                .Select(x => new ProdutoDaProducaoResponse(x.Id, x.Nome, x.PesoGramas)).ToList(),
            previstos.ConvertAll(x => ParaDia(
                cenario, x.Plano, x.Dia, x.Dia.DataPrevista, Cenario.Quantidades(x.Dia))),
            cenario.DatasOcupadas(null).Order().ToList());
    }

    /// <summary>
    /// Mostra, antes de registrar, como ficam os dias restantes do plano e quais pedidos são prejudicados.
    /// </summary>
    public async Task<AvaliacaoDaProducaoResponse> AvaliarAsync(
        AvaliarProducaoRequest dados, CancellationToken cancellationToken)
    {
        var cenario = await CarregarAsync(cancellationToken);
        var quantidades = ConsultaDePlanejamentos.ParaQuantidades(dados.Itens);
        var plano = dados.DiaId is { } id
            ? cenario.Planos.FirstOrDefault(x => x.Previstos.Any(d => d.Id == id))
                ?? throw new RegraNegocioException("Este dia não está mais previsto no plano.")
            : null;
        var novasQuantidades = dados.Redistribuicao?
            .ToDictionary(x => x.DiaId!.Value, x => ConsultaDePlanejamentos.ParaQuantidades(x.Itens));

        var depois = cenario with { Estoque = cenario.Estoque.Mais(quantidades) };
        var cobertura = depois.CoberturaGeral(depois.Agenda(mudar: x => Mudar(x, novasQuantidades)));
        var (precisa, proposta) = plano is null
            ? (false, [])
            : await ProporAsync(depois, plano, dados.DiaId!.Value, quantidades, x => Mudar(x, null), cancellationToken);

        return new AvaliacaoDaProducaoResponse(precisa, proposta,
            ConsultaDePlanejamentos.ParaPrejudicados(cenario, cenario.CoberturaGeral(), cobertura),
            ConsultaDePlanejamentos.ParaSobras(cenario, cobertura));

        DiaProposto? Mudar(PlanejamentoDia dia, Dictionary<int, Dictionary<int, int>>? novas) =>
            dia.Id == dados.DiaId
                ? null
                : new DiaProposto(
                    dia.DataPrevista == dados.Data ? dados.NovaDataDoOutroDia ?? dia.DataPrevista : dia.DataPrevista,
                    novas?.GetValueOrDefault(dia.Id) ?? Cenario.Quantidades(dia));
    }

    private async Task<(bool Precisa, List<DiaAbertoResponse> Proposta)> ProporAsync(
        Cenario depois, Planejamento plano, int diaFeito, Dictionary<int, int> quantidades,
        Func<PlanejamentoDia, DiaProposto?> mudar, CancellationToken cancellationToken)
    {
        // Os dias atrasados ficam por último, porque não atendem pedidos enquanto não forem reagendados.
        var dias = plano.Previstos.Where(x => x.Id != diaFeito)
            .Select(x => (Dia: x, mudar(x)!.Data))
            .OrderBy(x => x.Data < depois.Hoje).ThenBy(x => x.Data).ToList();
        if (dias.Count == 0)
            return (false, []);

        var restante = plano.Restante((await db.ProduzidoAsync(plano, cancellationToken)).Mais(quantidades));
        var previsto = dias.SelectMany(x => x.Dia.Itens).ToLookup(x => x.ProdutoId, x => x.Quantidade);
        if (restante.All(x => x.Value == previsto[x.Key].Sum()))
            return (false, []);

        var periodo = depois.CalcularPeriodo(null, plano.Id, mudar);
        var pesos = depois.Produtos.ToDictionary(x => x.Id, x => x.PesoGramas);
        var faltas = periodo.Cobertura.Itens.Where(x => x.Falta > 0).Select(x => (x.ProdutoId, x.Falta)).ToList();
        var totais = SugestaoDeDistribuicao.TotaisRestantes(restante, pesos,
            periodo.NecessidadesPossiveis, faltas, plano.CapacidadeDiaGramas, dias.Count);
        var porDia = totais is null
            ? null
            : SugestaoDeDistribuicao.PorDia(totais, pesos, faltas, plano.CapacidadeDiaGramas, dias.Count);

        return (true, (porDia ?? []).Select((x, i) => ParaDia(depois, plano, dias[i].Dia, dias[i].Data, x))
            .OrderBy(x => x.Data).ToList());
    }

    public async Task<ResultadoPaginado<ProducaoResumoResponse>> ListarAsync(
        FiltroPaginado filtro, CancellationToken cancellationToken)
    {
        var pagina = await db.Producoes.AsNoTracking().Include(x => x.Itens)
            .OrderByDescending(x => x.DataProducao).ThenByDescending(x => x.Id)
            .PaginarAsync(filtro, cancellationToken);
        var nomes = await NomesAsync(cancellationToken);
        var dias = pagina.Itens.Select(x => x.PlanejamentoDiaId).ToList();
        var planos = await db.Planejamentos.SelectMany(x => x.Dias).Where(x => dias.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.PlanejamentoId, cancellationToken);

        return new ResultadoPaginado<ProducaoResumoResponse>(
            pagina.Itens.Select(x => new ProducaoResumoResponse(x.Id, x.DataProducao, x.Status,
                x.PlanejamentoDiaId is { } dia ? planos[dia] : null, ParaItens(x, nomes))).ToList(),
            pagina.Total, pagina.Pagina, pagina.TamanhoPagina);
    }

    public async Task<ProducaoResponse> ObterAsync(int id, CancellationToken cancellationToken)
    {
        var producao = await db.Producoes.AsNoTracking().Include(x => x.Itens)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new RegistroNaoEncontradoException("Produção não encontrada.");
        var plano = producao.PlanejamentoDiaId is { } diaId
            ? await db.Planejamentos.AsNoTracking().Include(x => x.Dias)
                .SingleAsync(x => x.Dias.Any(d => d.Id == diaId), cancellationToken)
            : null;
        var prevista = plano?.Dias.Single(x => x.Id == producao.PlanejamentoDiaId).DataPrevista;
        var volta = producao.Status == StatusProducao.Confirmada && plano is { ReabreNoEstorno: true };

        return new ProducaoResponse(
            producao.Id, producao.DataProducao, producao.Status, producao.PesoTotalGramas,
            ParaItens(producao, await NomesAsync(cancellationToken)), producao.Observacao, producao.CriadoEm,
            producao.EstornadaEm, producao.MotivoEstorno, plano?.Id, prevista, volta,
            volta && (prevista < calendario.Hoje || await OcupadaAsync(prevista!.Value, id, cancellationToken)));
    }

    /// <summary>Se a data está tomada por outra produção, registrada ou prevista.</summary>
    internal async Task<bool> OcupadaAsync(DateOnly data, int exceto, CancellationToken cancellationToken) =>
        await db.Producoes.AnyAsync(x => x.Id != exceto && x.DataProducao == data
            && x.Status == StatusProducao.Confirmada, cancellationToken)
        || await db.Planejamentos.SelectMany(x => x.Dias).AnyAsync(
            x => x.DataPrevista == data && x.Status == StatusPlanejamentoDia.Previsto, cancellationToken);

    /// <summary>Pedidos que o estoque já atende por completo e que ainda não foram marcados como prontos.</summary>
    public async Task<List<PedidoCobertoResponse>> PedidosCobertosAsync(CancellationToken cancellationToken)
    {
        var cenario = await CarregarAsync(cancellationToken);

        return cenario.CoberturaGeral().Itens.GroupBy(x => x.PedidoId)
            .Where(x => x.All(i => i.Situacao == SituacaoDaCobertura.CobertoPeloEstoque))
            .Select(x => (Pedido: cenario.Pedido(x.Key), Itens: x))
            .Where(x => x.Pedido.Status != StatusPedido.Pronto)
            .Select(x => new PedidoCobertoResponse(
                x.Pedido.Id, x.Pedido.Versao, x.Pedido.ClienteNome, x.Pedido.DataEntrega,
                x.Itens.OrderBy(i => cenario.PosicaoDoProduto(i.ProdutoId))
                    .Select(i => new QuantidadeResponse(i.ProdutoId, cenario.NomeDoProduto(i.ProdutoId), i.Saldo))
                    .ToList()))
            .ToList();
    }

    private static DiaAbertoResponse ParaDia(Cenario cenario, Planejamento plano, PlanejamentoDia dia,
        DateOnly data, Dictionary<int, int> quantidades) =>
        new(dia.Id, plano.Id, data, data < cenario.Hoje, plano.CapacidadeDiaGramas,
            ConsultaDePlanejamentos.ParaResponse(cenario, quantidades));

    private Task<Dictionary<int, string>> NomesAsync(CancellationToken cancellationToken) =>
        db.Produtos.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nome, cancellationToken);

    private static List<QuantidadeResponse> ParaItens(Producao producao, Dictionary<int, string> nomes) =>
        producao.Itens.OrderBy(x => x.PesoUnitarioGramas).ThenBy(x => x.ProdutoId)
            .Select(x => new QuantidadeResponse(x.ProdutoId, nomes[x.ProdutoId], x.Quantidade)).ToList();
}
