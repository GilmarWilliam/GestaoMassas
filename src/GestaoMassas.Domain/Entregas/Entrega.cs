using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Pedidos;

namespace GestaoMassas.Domain.Entregas;

public enum StatusEntrega
{
    Confirmada,
    Estornada
}

/// <summary>
/// Rolos entregues de um pedido, de uma vez. Nunca é alterada: para corrigir, estorna-se e registra-se de novo.
/// </summary>
public class Entrega
{
    public const int TamanhoObservacao = 500;

    private readonly List<EntregaItem> _itens = [];

    public int Id { get; private set; }
    public int PedidoId { get; private set; }
    public Pedido Pedido { get; private set; } = null!;
    public DateOnly DataEntrega { get; private set; }
    public StatusEntrega Status { get; private set; }
    public string? Observacao { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public int CriadoPorId { get; private set; }
    public DateTime? EstornadaEm { get; private set; }
    public int? EstornadaPorId { get; private set; }
    public string? MotivoEstorno { get; private set; }

    public IReadOnlyCollection<EntregaItem> Itens => _itens;

    private Entrega() { }

    /// <summary>Registra a entrega e já atualiza o saldo e o status do pedido.</summary>
    /// <param name="quantidades">Rolos entregues, por produto.</param>
    public Entrega(Pedido pedido, DateOnly data, IReadOnlyDictionary<int, int> quantidades, string? observacao,
        DateOnly hoje, int criadoPorId)
    {
        if (data > hoje)
            throw new RegraNegocioException("A entrega só pode ser registrada no dia em que foi feita ou depois.");

        pedido.Entregar(quantidades);

        Pedido = pedido;
        DataEntrega = data;
        Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
        CriadoEm = DateTime.UtcNow;
        CriadoPorId = criadoPorId;
        _itens.AddRange(pedido.Itens.Where(x => quantidades.ContainsKey(x.ProdutoId))
            .Select(x => new EntregaItem(x, quantidades[x.ProdutoId])));
    }

    /// <summary>Desfaz a entrega inteira e devolve as quantidades ao saldo do pedido.</summary>
    public void Estornar(string motivo, int usuarioId)
    {
        if (Status == StatusEntrega.Estornada)
            throw new RegraNegocioException("Esta entrega já foi estornada.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new RegraNegocioException("Informe o motivo.");

        Pedido.EstornarEntrega(_itens.ToDictionary(x => x.PedidoItem.ProdutoId, x => x.Quantidade));

        Status = StatusEntrega.Estornada;
        EstornadaEm = DateTime.UtcNow;
        EstornadaPorId = usuarioId;
        MotivoEstorno = motivo.Trim();
    }
}

public class EntregaItem
{
    public int Id { get; private set; }
    public int EntregaId { get; private set; }
    public int PedidoItemId { get; private set; }
    public PedidoItem PedidoItem { get; private set; } = null!;
    public int Quantidade { get; private set; }

    private EntregaItem() { }

    internal EntregaItem(PedidoItem item, int quantidade)
    {
        PedidoItem = item;
        Quantidade = quantidade;
    }
}
