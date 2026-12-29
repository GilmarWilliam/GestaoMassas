namespace GestaoMassas.Domain.Calculos;

/// <summary>Sugere quantos rolos de cada produto fazer, com cada dia fechando exatamente a capacidade.</summary>
public static class SugestaoDeDistribuicao
{
    /// <summary>
    /// Garante os pedidos, repõe a segurança e distribui o excedente. Devolve null se os pesos dos produtos
    /// não permitirem fechar a capacidade exata.
    /// </summary>
    public static Dictionary<int, int>? Totais(IReadOnlyList<Necessidade> necessidades, int capacidadeDia, int dias)
    {
        var quantidades = necessidades.ToDictionary(x => x.Produto.ProdutoId, x => x.Obrigatoria);
        var resta = (long)capacidadeDia * dias - necessidades.Sum(x => x.PesoObrigatorio);

        if (resta < 0)
            return null;

        var pesoDaReposicao = necessidades.Sum(x => (long)x.Reposicao * x.Produto.PesoGramas);

        if (pesoDaReposicao <= resta)
        {
            foreach (var x in necessidades)
                quantidades[x.Produto.ProdutoId] += x.Reposicao;

            Repartir(resta - pesoDaReposicao, PesosDoExcedente(necessidades));
        }
        else
        {
            Repartir(resta, necessidades.Select(x => (long)x.Reposicao * x.Produto.PesoGramas).ToList());
        }

        return FecharPeso(quantidades, necessidades, (long)capacidadeDia * dias);

        // Divide o peso na proporção informada, em rolos inteiros, e completa pelos maiores restos.
        void Repartir(long peso, List<long> proporcoes)
        {
            var soma = proporcoes.Sum();
            if (peso == 0 || soma == 0)
                return;

            var partes = necessidades
                .Select((x, i) => (x.Produto, Rolos: (decimal)peso * proporcoes[i] / soma / x.Produto.PesoGramas))
                .Where(x => x.Rolos > 0)
                .ToList();
            var livre = peso;

            foreach (var (produto, rolos) in partes)
            {
                quantidades[produto.ProdutoId] += (int)rolos;
                livre -= (long)(int)rolos * produto.PesoGramas;
            }

            foreach (var (produto, _) in partes.OrderByDescending(x => x.Rolos % 1).ThenBy(x => x.Produto.PesoGramas))
            {
                if (produto.PesoGramas > livre)
                    continue;

                quantidades[produto.ProdutoId]++;
                livre -= produto.PesoGramas;
            }
        }
    }

    /// <summary>
    /// O que fazer nos dias que faltam de um plano. Mantém a meta quando ela ainda fecha os dias. Se um produto
    /// passou da meta, refaz a conta a partir da necessidade, atendendo antes os pedidos mais urgentes.
    /// </summary>
    /// <param name="restante">Rolos que faltam para a meta do plano.</param>
    /// <param name="faltas">Rolos que os pedidos esperam, do mais urgente ao menos urgente.</param>
    public static Dictionary<int, int>? TotaisRestantes(
        IReadOnlyDictionary<int, int> restante, IReadOnlyDictionary<int, int> pesos,
        IReadOnlyList<Necessidade> necessidades, IEnumerable<(int ProdutoId, int Quantidade)> faltas,
        int capacidadeDia, int dias)
    {
        var peso = (long)capacidadeDia * dias;

        if (restante.Sum(x => (long)x.Value * pesos[x.Key]) == peso)
            return restante.ToDictionary();

        if (necessidades.Sum(x => x.PesoObrigatorio) <= peso)
            return Totais(necessidades, capacidadeDia, dias);

        // Nem todos os pedidos cabem nos dias que faltam.
        var garantidos = necessidades.ToDictionary(x => x.Produto.ProdutoId, _ => 0);

        foreach (var (produto, quantidade) in faltas)
        {
            var cabem = (int)Math.Min(quantidade, peso / pesos[produto]);
            garantidos[produto] += cabem;
            peso -= (long)cabem * pesos[produto];
        }

        return Totais(necessidades.Select(x => new Necessidade(x.Produto, garantidos[x.Produto.ProdutoId],
            x.Obrigatoria - garantidos[x.Produto.ProdutoId])).ToList(), capacidadeDia, dias);
    }

    /// <summary>
    /// Reparte os totais em dias de peso exato. Os rolos dos pedidos mais urgentes vão para os primeiros dias.
    /// </summary>
    /// <param name="faltas">Rolos que os pedidos esperam, do mais urgente ao menos urgente.</param>
    public static List<Dictionary<int, int>>? PorDia(
        IReadOnlyDictionary<int, int> totais, IReadOnlyDictionary<int, int> pesos,
        IEnumerable<(int ProdutoId, int Quantidade)> faltas, int capacidadeDia, int dias)
    {
        var restante = totais.ToDictionary();
        var urgentes = LimitarAosTotais();
        var resultado = new List<Dictionary<int, int>>();

        for (var i = 0; i < dias; i++)
        {
            var dia = MontarDia(restante, pesos, urgentes, capacidadeDia);
            if (dia is null)
                return null;

            resultado.Add(dia);

            foreach (var (produto, quantidade) in dia)
            {
                restante[produto] -= quantidade;
                DescontarUrgentes(produto, quantidade);
            }
        }

        return resultado;

        // Os dias podem não ter rolos para todos os pedidos: só conta como urgente o que será feito.
        List<(int ProdutoId, int Quantidade)> LimitarAosTotais()
        {
            var livres = totais.ToDictionary();
            var limitados = new List<(int, int)>();

            foreach (var (produto, quantidade) in faltas)
            {
                var parte = Math.Min(quantidade, livres.GetValueOrDefault(produto));
                if (parte == 0)
                    continue;

                limitados.Add((produto, parte));
                livres[produto] -= parte;
            }

            return limitados;
        }

        void DescontarUrgentes(int produto, int quantidade)
        {
            for (var i = 0; i < urgentes.Count && quantidade > 0; i++)
            {
                if (urgentes[i].ProdutoId != produto)
                    continue;

                var parte = Math.Min(quantidade, urgentes[i].Quantidade);
                urgentes[i] = (produto, urgentes[i].Quantidade - parte);
                quantidade -= parte;
            }

            urgentes.RemoveAll(x => x.Quantidade == 0);
        }
    }

    private static Dictionary<int, int>? MontarDia(
        Dictionary<int, int> restante, IReadOnlyDictionary<int, int> pesos,
        List<(int ProdutoId, int Quantidade)> urgentes, int capacidadeDia)
    {
        var escolhidos = new List<int>();
        var livre = capacidadeDia;

        foreach (var (produto, quantidade) in urgentes)
        {
            var cabem = Math.Min(quantidade, livre / pesos[produto]);
            escolhidos.AddRange(Enumerable.Repeat(produto, cabem));
            livre -= cabem * pesos[produto];
        }

        // Se o que sobrou no dia não fechar com os rolos restantes, devolve os menos urgentes e tenta de novo.
        while (true)
        {
            var disponiveis = restante.ToDictionary(
                x => x.Key, x => x.Value - escolhidos.Count(produto => produto == x.Key));

            if (Completar(livre, disponiveis, pesos) is { } complemento)
            {
                foreach (var produto in escolhidos)
                    complemento[produto] = complemento.GetValueOrDefault(produto) + 1;

                return complemento.Where(x => x.Value > 0).ToDictionary();
            }

            if (escolhidos.Count == 0)
                return null;

            livre += pesos[escolhidos[^1]];
            escolhidos.RemoveAt(escolhidos.Count - 1);
        }
    }

    /// <summary>Combinação de rolos com o peso exato, tomando proporcionalmente ao que está disponível.</summary>
    private static Dictionary<int, int>? Completar(
        int peso, Dictionary<int, int> disponiveis, IReadOnlyDictionary<int, int> pesos)
    {
        var pesoDisponivel = disponiveis.Sum(x => (long)x.Value * pesos[x.Key]);
        if (pesoDisponivel < peso)
            return null;

        var escolha = disponiveis.ToDictionary(
            x => x.Key, x => pesoDisponivel == 0 ? 0 : (int)((long)peso * x.Value / pesoDisponivel));

        // Ajusta a parte que não fechou, devolvendo rolos aos poucos até existir uma combinação exata.
        while (true)
        {
            var livre = peso - escolha.Sum(x => x.Value * pesos[x.Key]);
            var limites = disponiveis.ToDictionary(x => x.Key, x => x.Value - escolha[x.Key]);

            if (Combinar(livre, limites, pesos) is { } ajuste)
            {
                foreach (var (produto, quantidade) in ajuste)
                    escolha[produto] += quantidade;

                return escolha;
            }

            if (escolha.All(x => x.Value == 0))
                return null;

            escolha[escolha.MaxBy(x => x.Value).Key]--;
        }
    }

    /// <summary>
    /// Completa o peso total com os menores formatos. Se não fechar, troca rolos do excedente,
    /// nunca os que os pedidos esperam.
    /// </summary>
    private static Dictionary<int, int>? FecharPeso(
        Dictionary<int, int> quantidades, IReadOnlyList<Necessidade> necessidades, long pesoTotal)
    {
        var pesos = necessidades.ToDictionary(x => x.Produto.ProdutoId, x => x.Produto.PesoGramas);
        var excedentes = necessidades.ToDictionary(
            x => x.Produto.ProdutoId, x => quantidades[x.Produto.ProdutoId] - x.Obrigatoria);

        while (true)
        {
            var livre = (int)Math.Min(int.MaxValue, pesoTotal - quantidades.Sum(x => (long)x.Value * pesos[x.Key]));

            if (Combinar(livre, pesos.ToDictionary(x => x.Key, x => livre / x.Value), pesos) is { } ajuste)
            {
                foreach (var (produto, quantidade) in ajuste)
                    quantidades[produto] += quantidade;

                return quantidades;
            }

            if (excedentes.Values.All(x => x <= 0))
                return null;

            var maior = excedentes.MaxBy(x => x.Value).Key;
            excedentes[maior]--;
            quantidades[maior]--;
        }
    }

    /// <summary>Rolos que somam exatamente o peso, sem passar dos limites, preferindo os menores formatos.</summary>
    private static Dictionary<int, int>? Combinar(
        int peso, Dictionary<int, int> limites, IReadOnlyDictionary<int, int> pesos)
    {
        if (peso == 0)
            return [];

        var unidade = pesos.Values.Aggregate(peso, MaximoDivisorComum);
        var alvo = peso / unidade;
        var formatos = limites.Where(x => x.Value > 0 && pesos[x.Key] <= peso)
            .OrderByDescending(x => pesos[x.Key]).ThenBy(x => x.Key).ToList();

        // usados[f][s]: rolos do formato f na combinação que soma s com os formatos até f; -1 se não houver.
        var usados = new int[formatos.Count][];
        var alcancavel = new bool[alvo + 1];
        alcancavel[0] = true;

        for (var f = 0; f < formatos.Count; f++)
        {
            var tamanho = pesos[formatos[f].Key] / unidade;
            usados[f] = new int[alvo + 1];

            for (var soma = 0; soma <= alvo; soma++)
            {
                if (alcancavel[soma])
                    continue;

                usados[f][soma] = soma >= tamanho && usados[f][soma - tamanho] is >= 0 and var antes
                    && antes < formatos[f].Value ? antes + 1 : -1;
            }

            for (var soma = 0; soma <= alvo; soma++)
                alcancavel[soma] |= usados[f][soma] > 0;
        }

        if (!alcancavel[alvo])
            return null;

        var resultado = new Dictionary<int, int>();

        for (var f = formatos.Count - 1; f >= 0; f--)
        {
            resultado[formatos[f].Key] = usados[f][alvo];
            alvo -= usados[f][alvo] * (pesos[formatos[f].Key] / unidade);
        }

        return resultado;
    }

    /// <summary>Segurança; sem ela, a demanda; sem nenhuma das duas, partes iguais.</summary>
    private static List<long> PesosDoExcedente(IReadOnlyList<Necessidade> necessidades)
    {
        var seguranca = necessidades.Select(x => (long)x.Produto.EstoqueSeguranca * x.Produto.PesoGramas).ToList();
        if (seguranca.Any(x => x > 0))
            return seguranca;

        var demanda = necessidades.Select(x => x.PesoObrigatorio).ToList();
        return demanda.Any(x => x > 0) ? demanda : necessidades.Select(_ => 1L).ToList();
    }

    private static int MaximoDivisorComum(int a, int b) => b == 0 ? a : MaximoDivisorComum(b, a % b);
}
