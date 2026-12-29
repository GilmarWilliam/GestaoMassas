namespace GestaoMassas.Domain.Calculos;

/// <summary>Pedido que gera demanda, com o saldo a entregar de cada produto e os planos em aberto a que pertence.</summary>
public record Demanda(
    int PedidoId, DateOnly DataEntrega, DateOnly DataPedido, IReadOnlySet<int> Planos,
    IReadOnlyDictionary<int, int> Saldos);

/// <summary>Dia de um plano em aberto que ainda pode ser produzido. Dias atrasados não devem ser informados.</summary>
/// <param name="Ordem">Posição do plano pela última confirmação: os mais antigos são atendidos antes.</param>
public record DiaPlanejado(int PlanoId, int Ordem, DateOnly Data, IReadOnlyDictionary<int, int> Quantidades);

public enum SituacaoDaCobertura
{
    CobertoPeloEstoque,
    CobertoPelaProducao,
    CobertoComAtraso,
    Parcial,
    SemCobertura
}

/// <param name="UltimaProducao">Data em que fica pronta a última parte planejada para este item.</param>
public record CoberturaDoItem(
    int PedidoId, int ProdutoId, DateOnly DataEntrega, int Saldo, int DoEstoque, int DaProducao,
    DateOnly? UltimaProducao)
{
    public int Falta => Saldo - DoEstoque - DaProducao;

    public int DiasDeAtraso =>
        UltimaProducao is { } data ? Math.Max(0, data.DayNumber - DataEntrega.DayNumber) : 0;

    public SituacaoDaCobertura Situacao =>
        Falta == Saldo ? SituacaoDaCobertura.SemCobertura
        : Falta > 0 ? SituacaoDaCobertura.Parcial
        : DiasDeAtraso > 0 ? SituacaoDaCobertura.CobertoComAtraso
        : DaProducao > 0 ? SituacaoDaCobertura.CobertoPelaProducao
        : SituacaoDaCobertura.CobertoPeloEstoque;
}

/// <param name="Itens">Por data de entrega, data do pedido e número.</param>
/// <param name="Sobras">Por produto, o que resta do estoque e da produção planejada.</param>
public record Cobertura(IReadOnlyList<CoberturaDoItem> Itens, IReadOnlyDictionary<int, int> Sobras)
{
    public int Falta(int produtoId) => Itens.Where(x => x.ProdutoId == produtoId).Sum(x => x.Falta);

    public int Sobra(int produtoId) => Sobras.GetValueOrDefault(produtoId);
}

/// <summary>
/// Diz de onde sai cada rolo pedido, usando cada um uma única vez:
/// 1. o estoque atende as entregas mais próximas;
/// 2. a produção de cada plano atende primeiro os pedidos do próprio plano, mesmo com atraso;
/// 3. a sobra do plano atende outros pedidos, só se ficar pronta até a entrega;
/// 4. o que ainda faltar tenta usar sobras trocando a produção de outro pedido, sem atrasá-lo.
/// </summary>
/// <remarks>
/// Os planos são percorridos um de cada vez, na ordem de confirmação. Assim um plano novo só recebe o que
/// os anteriores não cobriam, e confirmar um plano que cobre a necessidade sempre a leva a zero.
/// </remarks>
public static class CalculoDeCobertura
{
    public static Cobertura Calcular(
        IEnumerable<Demanda> demandas, IReadOnlyDictionary<int, int> estoque, IEnumerable<DiaPlanejado> dias)
    {
        var pedidos = demandas
            .OrderBy(x => x.DataEntrega).ThenBy(x => x.DataPedido).ThenBy(x => x.PedidoId).ToList();
        var agenda = dias.OrderBy(x => x.Ordem).ThenBy(x => x.PlanoId).ThenBy(x => x.Data).ToList();
        var posicao = pedidos.Select((x, i) => (x.PedidoId, i)).ToDictionary(x => x.PedidoId, x => x.i);

        var produtos = pedidos.SelectMany(x => x.Saldos.Keys)
            .Concat(estoque.Keys).Concat(agenda.SelectMany(x => x.Quantidades.Keys)).Distinct().Order();

        var itens = new List<CoberturaDoItem>();
        var sobras = new Dictionary<int, int>();

        foreach (var produto in produtos)
        {
            var calculo = new CalculoDoProduto(
                pedidos.Where(x => x.Saldos.GetValueOrDefault(produto) > 0)
                    .Select(x => new Pedido(x, x.Saldos[produto])).ToList(),
                agenda.Where(x => x.Quantidades.GetValueOrDefault(produto) > 0)
                    .Select(x => new Dia(x, x.Quantidades[produto])).ToList(),
                estoque.GetValueOrDefault(produto));

            itens.AddRange(calculo.Executar(produto));
            sobras[produto] = calculo.Sobra;
        }

        return new Cobertura(itens.OrderBy(x => posicao[x.PedidoId]).ThenBy(x => x.ProdutoId).ToList(), sobras);
    }

    private sealed class Pedido(Demanda demanda, int saldo)
    {
        public Demanda Demanda { get; } = demanda;
        public int Saldo { get; } = saldo;
        public int Falta { get; set; } = saldo;
        public int DoEstoque { get; set; }
        public Dictionary<Dia, int> Dias { get; } = [];

        public bool EhDoPlano(Dia dia) => Demanda.Planos.Contains(dia.PlanoId);
        public bool ProntoATempo(Dia dia) => dia.Data <= Demanda.DataEntrega;
    }

    private sealed class Dia(DiaPlanejado dia, int quantidade)
    {
        public int PlanoId { get; } = dia.PlanoId;
        public DateOnly Data { get; } = dia.Data;
        public int Livre { get; set; } = quantidade;
    }

    private sealed class CalculoDoProduto(List<Pedido> pedidos, List<Dia> dias, int estoque)
    {
        public int Sobra => estoque + dias.Sum(x => x.Livre);

        public IEnumerable<CoberturaDoItem> Executar(int produtoId)
        {
            foreach (var pedido in pedidos)
            {
                pedido.DoEstoque = Math.Min(estoque, pedido.Falta);
                pedido.Falta -= pedido.DoEstoque;
                estoque -= pedido.DoEstoque;
            }

            foreach (var plano in dias.GroupBy(x => x.PlanoId))
            {
                Atender(plano, (pedido, dia) => pedido.EhDoPlano(dia));
                Atender(plano, (pedido, dia) => pedido.ProntoATempo(dia));
            }

            foreach (var pedido in pedidos)
                while (pedido.Falta > 0 && Remanejar(pedido)) { }

            return pedidos.Select(x => new CoberturaDoItem(
                x.Demanda.PedidoId, produtoId, x.Demanda.DataEntrega, x.Saldo, x.DoEstoque,
                x.Dias.Values.Sum(), x.Dias.Count > 0 ? x.Dias.Keys.Max(d => d.Data) : null));
        }

        private void Atender(IEnumerable<Dia> plano, Func<Pedido, Dia, bool> pode)
        {
            foreach (var pedido in pedidos)
                foreach (var dia in plano)
                    if (pode(pedido, dia))
                        Usar(pedido, dia, Math.Min(dia.Livre, pedido.Falta));
        }

        private static void Usar(Pedido pedido, Dia dia, int quantidade)
        {
            if (quantidade == 0)
                return;

            dia.Livre -= quantidade;
            pedido.Falta -= quantidade;
            pedido.Dias[dia] = pedido.Dias.GetValueOrDefault(dia) + quantidade;
        }

        /// <summary>
        /// Procura uma sequência de trocas que libere rolos para o pedido: ele usa o dia de outro pedido,
        /// que passa a usar uma sobra igualmente boa para ele.
        /// </summary>
        private bool Remanejar(Pedido inicial)
        {
            // Para cada pedido alcançado: quem quer o lugar dele e em qual dia.
            var origem = new Dictionary<Pedido, (Pedido Quer, Dia Dia)?> { [inicial] = null };
            var fila = new Queue<Pedido>([inicial]);

            while (fila.TryDequeue(out var pedido))
            {
                foreach (var dia in dias)
                {
                    if (!PodeUsar(pedido, dia, origem[pedido]?.Dia))
                        continue;

                    if (dia.Livre > 0)
                    {
                        Trocar(pedido, dia, origem);
                        return true;
                    }

                    foreach (var outro in pedidos)
                        if (outro.Dias.ContainsKey(dia) && origem.TryAdd(outro, (pedido, dia)))
                            fila.Enqueue(outro);
                }
            }

            return false;
        }

        private static bool PodeUsar(Pedido pedido, Dia novo, Dia? atual) =>
            pedido.ProntoATempo(novo) || (pedido.EhDoPlano(novo) && (atual is null || novo.Data <= atual.Data));

        private static void Trocar(
            Pedido ultimo, Dia livre, Dictionary<Pedido, (Pedido Quer, Dia Dia)?> origem)
        {
            var quantidade = livre.Livre;
            var primeiro = ultimo;

            while (origem[primeiro] is { } passo)
            {
                quantidade = Math.Min(quantidade, primeiro.Dias[passo.Dia]);
                primeiro = passo.Quer;
            }

            quantidade = Math.Min(quantidade, primeiro.Falta);

            // De trás para frente: cada um passa ao novo dia e libera o seu para o anterior.
            for (var (pedido, dia) = (ultimo, livre); ;)
            {
                if (origem[pedido] is not { } passo)
                {
                    Usar(pedido, dia, quantidade);
                    return;
                }

                pedido.Dias[passo.Dia] -= quantidade;
                if (pedido.Dias[passo.Dia] == 0)
                    pedido.Dias.Remove(passo.Dia);

                passo.Dia.Livre += quantidade;
                pedido.Falta += quantidade;
                Usar(pedido, dia, quantidade);
                (pedido, dia) = (passo.Quer, passo.Dia);
            }
        }
    }
}
