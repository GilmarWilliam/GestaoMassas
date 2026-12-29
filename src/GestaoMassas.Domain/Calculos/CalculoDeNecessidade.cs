namespace GestaoMassas.Domain.Calculos;

public record ProdutoDoCalculo(int ProdutoId, int PesoGramas, int EstoqueSeguranca);

/// <param name="Obrigatoria">Rolos de pedidos sem cobertura.</param>
/// <param name="Reposicao">Rolos para atingir o estoque de segurança. É uma meta, não uma exigência.</param>
public record Necessidade(ProdutoDoCalculo Produto, int Obrigatoria, int Reposicao)
{
    public long PesoObrigatorio => (long)Obrigatoria * Produto.PesoGramas;
    public long PesoTotal => PesoObrigatorio + (long)Reposicao * Produto.PesoGramas;
}

public static class CalculoDeNecessidade
{
    public static List<Necessidade> Calcular(IEnumerable<ProdutoDoCalculo> produtos, Cobertura cobertura) =>
        produtos.Select(x => new Necessidade(
            x, cobertura.Falta(x.ProdutoId), Math.Max(0, x.EstoqueSeguranca - cobertura.Sobra(x.ProdutoId)))).ToList();

    public static int DiasMinimos(IEnumerable<Necessidade> necessidades, int capacidadeDia) =>
        Dias(necessidades.Sum(x => x.PesoObrigatorio), capacidadeDia);

    public static int DiasParaMeta(IEnumerable<Necessidade> necessidades, int capacidadeDia) =>
        Dias(necessidades.Sum(x => x.PesoTotal), capacidadeDia);

    private static int Dias(long peso, int capacidadeDia) => (int)((peso + capacidadeDia - 1) / capacidadeDia);
}
