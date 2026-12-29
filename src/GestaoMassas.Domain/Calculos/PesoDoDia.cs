using GestaoMassas.Domain.Comum;

namespace GestaoMassas.Domain.Calculos;

/// <summary>A regra central do sistema: cada dia de produção soma exatamente a capacidade.</summary>
public static class PesoDoDia
{
    public static void Exigir(IReadOnlyDictionary<int, int> quantidades,
        IReadOnlyDictionary<int, ProdutoDoCalculo> produtos, int capacidadeGramas, DateOnly data)
    {
        if (quantidades.Any(x => x.Value <= 0 || !produtos.ContainsKey(x.Key)))
            throw new RegraNegocioException($"Confira os produtos e as quantidades do dia {data:dd/MM/yyyy}.");

        if (quantidades.Sum(x => (long)x.Value * produtos[x.Key].PesoGramas) != capacidadeGramas)
            throw new RegraNegocioException(
                $"A produção do dia {data:dd/MM/yyyy} precisa somar exatamente {capacidadeGramas / 1000m:0.###} kg.");
    }
}
