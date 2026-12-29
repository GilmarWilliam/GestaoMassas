using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Producoes;

internal static class ProducoesDoPlano
{
    /// <summary>Produções confirmadas dos dias realizados, pelo id do dia.</summary>
    public static async Task<Dictionary<int, Producao>> ProducoesPorDiaAsync(
        this IAppDbContext db, IEnumerable<Planejamento> planos, CancellationToken cancellationToken)
    {
        var dias = planos.SelectMany(x => x.Dias)
            .Where(x => x.Status == StatusPlanejamentoDia.Realizado).Select(x => (int?)x.Id).ToList();

        return await db.Producoes.AsNoTracking().Include(x => x.Itens)
            .Where(x => x.Status == StatusProducao.Confirmada && dias.Contains(x.PlanejamentoDiaId))
            .ToDictionaryAsync(x => x.PlanejamentoDiaId!.Value, cancellationToken);
    }

    /// <summary>Rolos já produzidos no plano, por produto.</summary>
    public static async Task<Dictionary<int, int>> ProduzidoAsync(
        this IAppDbContext db, Planejamento plano, CancellationToken cancellationToken) =>
        Somar((await db.ProducoesPorDiaAsync([plano], cancellationToken)).Values);

    public static Dictionary<int, int> Somar(IEnumerable<Producao> producoes) =>
        producoes.SelectMany(x => x.Itens).GroupBy(x => x.ProdutoId, x => x.Quantidade)
            .ToDictionary(x => x.Key, x => x.Sum());

    public static Dictionary<int, int> Mais(
        this IReadOnlyDictionary<int, int> quantidades, IReadOnlyDictionary<int, int> outras) =>
        quantidades.Concat(outras).GroupBy(x => x.Key, x => x.Value).ToDictionary(x => x.Key, x => x.Sum());
}
