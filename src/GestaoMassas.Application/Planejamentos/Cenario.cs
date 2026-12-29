using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Planejamentos;

public record PedidoDoCenario(
    int Id, int Versao, string ClienteNome, DateOnly DataEntrega, DateOnly DataPedido, StatusPedido Status,
    IReadOnlyDictionary<int, int> Saldos);

/// <summary>
/// Retrato dos pedidos, do estoque e dos planos em aberto em um momento. Todos os cálculos de necessidade e
/// cobertura partem daqui, para que as telas nunca mostrem números diferentes entre si.
/// </summary>
public record Cenario
{
    public required DateOnly Hoje { get; init; }
    public required Configuracao Configuracao { get; init; }
    public required List<Produto> Produtos { get; init; }
    public required IReadOnlyList<PedidoDoCenario> Pedidos { get; init; }
    public required IReadOnlyDictionary<int, int> Estoque { get; init; }

    /// <summary>Do mais antigo ao mais novo, pela última confirmação.</summary>
    public required IReadOnlyList<Planejamento> Planos { get; init; }

    /// <summary>Datas de hoje em diante com produção já registrada. Na prática, só hoje.</summary>
    public required IReadOnlyList<DateOnly> DatasProduzidas { get; init; }

    public static async Task<Cenario> CarregarAsync(
        IAppDbContext db, DateOnly hoje, CancellationToken cancellationToken)
    {
        var pedidos = await db.Pedidos.AsNoTracking()
            .Where(x => x.Status == StatusPedido.Confirmado || x.Status == StatusPedido.EmProducao
                || x.Status == StatusPedido.Pronto)
            .Select(x => new
            {
                x.Id, x.Versao, ClienteNome = x.Cliente!.Nome, x.DataEntregaPrevista, x.DataPedido, x.Status,
                Itens = x.Itens.Select(i => new
                {
                    i.ProdutoId, Saldo = i.QuantidadeSolicitada - i.QuantidadeEntregue - i.QuantidadeCancelada
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        return new Cenario
        {
            Hoje = hoje,
            Configuracao = await db.Configuracoes.AsNoTracking().SingleAsync(cancellationToken),
            Produtos = await db.Produtos.AsNoTracking()
                .OrderBy(x => x.PesoGramas).ThenBy(x => x.Id).ToListAsync(cancellationToken),
            Estoque = await db.EstoqueSaldos.AsNoTracking()
                .ToDictionaryAsync(x => x.ProdutoId, x => x.Quantidade, cancellationToken),
            Planos = await db.Planejamentos.AsNoTrackingWithIdentityResolution()
                .Include(x => x.Dias).ThenInclude(x => x.Itens).Include(x => x.Pedidos).Include(x => x.Itens)
                .Where(x => x.Status == StatusPlanejamento.Confirmado)
                .OrderBy(x => x.RevisadoEm).ThenBy(x => x.Id)
                .ToListAsync(cancellationToken),
            DatasProduzidas = await db.Producoes
                .Where(x => x.Status == StatusProducao.Confirmada && x.DataProducao >= hoje)
                .Select(x => x.DataProducao).ToListAsync(cancellationToken),
            Pedidos = pedidos.ConvertAll(x => new PedidoDoCenario(
                x.Id, x.Versao, x.ClienteNome, x.DataEntregaPrevista, x.DataPedido, x.Status,
                x.Itens.ToDictionary(i => i.ProdutoId, i => i.Saldo)))
        };
    }

    public string NomeDoProduto(int id) => Produtos.First(x => x.Id == id).Nome;

    /// <summary>Posição na ordem em que os produtos aparecem nas telas.</summary>
    public int PosicaoDoProduto(int id) => Produtos.FindIndex(x => x.Id == id);

    public PedidoDoCenario Pedido(int id) => Pedidos.First(x => x.Id == id);

    /// <summary>Datas de hoje em diante com produção registrada ou prevista em outro plano.</summary>
    public HashSet<DateOnly> DatasOcupadas(int? exceto) =>
        Planos.Where(x => x.Id != exceto).SelectMany(DiasPorVir).Select(x => x.DataPrevista)
            .Concat(DatasProduzidas).ToHashSet();

    /// <summary>Dias que ainda contam como cobertura. Os atrasados ficam de fora.</summary>
    public IEnumerable<PlanejamentoDia> DiasPorVir(Planejamento plano) =>
        plano.Previstos.Where(x => !x.Atrasado(Hoje));

    public static Dictionary<int, int> Quantidades(PlanejamentoDia dia) =>
        dia.Itens.ToDictionary(x => x.ProdutoId, x => x.Quantidade);

    /// <summary>Todos os dias por vir, na forma usada pelo cálculo.</summary>
    /// <param name="mudar">Simula outra data ou outras quantidades para um dia, ou o retira com null.</param>
    public List<DiaPlanejado> Agenda(int? exceto = null, Func<PlanejamentoDia, DiaProposto?>? mudar = null) =>
        Planos.SelectMany((plano, ordem) => plano.Previstos
                .Select(mudar ?? (x => new DiaProposto(x.DataPrevista, Quantidades(x))))
                .OfType<DiaProposto>()
                .Where(x => x.Data >= Hoje)
                .Select(x => new DiaPlanejado(plano.Id, ordem, x.Data, x.Quantidades)))
            .Where(x => x.PlanoId != exceto)
            .ToList();

    public Demanda ParaDemanda(PedidoDoCenario pedido) =>
        new(pedido.Id, pedido.DataEntrega, pedido.DataPedido,
            Planos.Where(p => p.Pedidos.Any(x => x.PedidoId == pedido.Id)).Select(p => p.Id).ToHashSet(),
            pedido.Saldos);

    /// <summary>Cobertura de todos os pedidos que geram demanda.</summary>
    public Cobertura CoberturaGeral(IEnumerable<DiaPlanejado>? agenda = null) =>
        CalculoDeCobertura.Calcular(Pedidos.Select(ParaDemanda), Estoque, agenda ?? Agenda());

    public Planejamento PlanoEmAberto(int id) =>
        Planos.FirstOrDefault(x => x.Id == id)
        ?? throw new RegraNegocioException("Este plano não está mais em aberto.");

    /// <summary>
    /// Necessidade até a data limite. Entram os pedidos do período, os atrasados e os que já pertencem a um plano
    /// em aberto. No ajuste, os dias do próprio plano são desconsiderados, porque serão refeitos.
    /// </summary>
    public CalculoDoPeriodo CalcularPeriodo(
        DateOnly? dataLimite, int? planejamentoId, Func<PlanejamentoDia, DiaProposto?>? mudar = null)
    {
        var plano = planejamentoId is { } id ? PlanoEmAberto(id) : null;
        var limite = plano?.DataLimite ?? dataLimite ?? throw new RegraNegocioException("Informe a data limite.");
        var demandas = Pedidos.Select(ParaDemanda).ToList();
        var incluidas = demandas.Where(x => x.DataEntrega <= limite || x.Planos.Count > 0).ToList();
        var cobertura = CalculoDeCobertura.Calcular(incluidas, Estoque, Agenda(planejamentoId, mudar));

        var produtos = Produtos
            .Where(x => x.Ativo || incluidas.Exists(d => d.Saldos.GetValueOrDefault(x.Id) > 0))
            .Select(x => new ProdutoDoCalculo(x.Id, x.PesoGramas, x.Ativo ? x.EstoqueSeguranca : 0));

        return new CalculoDoPeriodo(limite, plano?.CapacidadeDiaGramas ?? Configuracao.CapacidadeDiaGramas,
            incluidas, cobertura, CalculoDeNecessidade.Calcular(produtos, cobertura));
    }
}

public record CalculoDoPeriodo(
    DateOnly DataLimite, int CapacidadeDiaGramas, List<Demanda> Demandas, Cobertura Cobertura,
    List<Necessidade> Necessidades)
{
    /// <summary>Exclui os produtos sem pedido cujo rolo pesa mais que a produção do dia: nunca caberiam.</summary>
    public List<Necessidade> NecessidadesPossiveis =>
        Necessidades.FindAll(x => x.Obrigatoria > 0 || x.Produto.PesoGramas <= CapacidadeDiaGramas);

    /// <summary>Pedidos sem cobertura completa: são eles que dependem do plano.</summary>
    public HashSet<int> PedidosDescobertos =>
        Cobertura.Itens.Where(x => x.Falta > 0).Select(x => x.PedidoId).ToHashSet();
}
