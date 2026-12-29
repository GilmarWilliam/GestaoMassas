using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Producoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Dashboard;

/// <param name="Confirmados">Só os que ainda não entraram em produção nem estão prontos.</param>
/// <param name="AguardandoEntrega">Todos os que ainda têm rolos a entregar: confirmados, em produção e prontos.</param>
/// <param name="NecessidadeAte">Entrega mais distante, para que a necessidade considere todos os pedidos.</param>
/// <param name="Necessidade">Rolos que faltam produzir, além do estoque e do que já está planejado.</param>
public record DashboardResponse(
    int Pendentes, int Confirmados, int AguardandoEntrega,
    DateOnly NecessidadeAte, IReadOnlyList<QuantidadeResponse> Necessidade, long NecessidadeGramas,
    IReadOnlyList<SaldoResponse> Estoque, IReadOnlyList<ProximaEntregaResponse> ProximasEntregas,
    IReadOnlyList<ProducaoRecenteResponse> ProducoesRecentes);

/// <param name="Itens">O que ainda falta entregar.</param>
public record ProximaEntregaResponse(
    int PedidoId, string ClienteNome, DateOnly DataEntrega, bool Atrasada, StatusPedido Status,
    IReadOnlyList<QuantidadeResponse> Itens);

public record ProducaoRecenteResponse(int Id, DateOnly Data, IReadOnlyList<QuantidadeResponse> Itens);

/// <summary>Resumo do dia. Usa os mesmos cálculos das outras telas, para que os números sempre coincidam.</summary>
public class DashboardService(IAppDbContext db, Calendario calendario, EstoqueService estoque)
{
    private const int TamanhoDasListas = 5;

    public async Task<DashboardResponse> ObterAsync(CancellationToken cancellationToken)
    {
        var cenario = await Cenario.CarregarAsync(db, calendario.Hoje, cancellationToken);
        var entregas = cenario.Pedidos
            .OrderBy(x => x.DataEntrega).ThenBy(x => x.DataPedido).ThenBy(x => x.Id).ToList();
        var limite = entregas.Count > 0 && entregas[^1].DataEntrega > cenario.Hoje
            ? entregas[^1].DataEntrega
            : cenario.Hoje;
        var necessidade = cenario.CalcularPeriodo(limite, null).Necessidades.FindAll(x => x.Obrigatoria > 0);

        return new DashboardResponse(
            await db.Pedidos.CountAsync(x => x.Status == StatusPedido.Pendente, cancellationToken),
            entregas.Count(x => x.Status == StatusPedido.Confirmado),
            entregas.Count,
            limite,
            necessidade.ConvertAll(x => new QuantidadeResponse(
                x.Produto.ProdutoId, cenario.NomeDoProduto(x.Produto.ProdutoId), x.Obrigatoria)),
            necessidade.Sum(x => x.PesoObrigatorio),
            await estoque.ListarSaldosAsync(cancellationToken),
            entregas.Take(TamanhoDasListas).Select(x => new ProximaEntregaResponse(
                x.Id, x.ClienteNome, x.DataEntrega, x.DataEntrega < cenario.Hoje, x.Status,
                x.Saldos.Where(s => s.Value > 0).OrderBy(s => cenario.PosicaoDoProduto(s.Key))
                    .Select(s => new QuantidadeResponse(s.Key, cenario.NomeDoProduto(s.Key), s.Value)).ToList()))
                .ToList(),
            await ProducoesRecentesAsync(cenario, cancellationToken));
    }

    private async Task<List<ProducaoRecenteResponse>> ProducoesRecentesAsync(
        Cenario cenario, CancellationToken cancellationToken)
    {
        var producoes = await db.Producoes.AsNoTracking().Include(x => x.Itens)
            .Where(x => x.Status == StatusProducao.Confirmada)
            .OrderByDescending(x => x.DataProducao).Take(TamanhoDasListas)
            .ToListAsync(cancellationToken);

        return producoes.ConvertAll(x => new ProducaoRecenteResponse(x.Id, x.DataProducao,
            x.Itens.OrderBy(i => cenario.PosicaoDoProduto(i.ProdutoId))
                .Select(i => new QuantidadeResponse(i.ProdutoId, cenario.NomeDoProduto(i.ProdutoId), i.Quantidade))
                .ToList()));
    }
}
