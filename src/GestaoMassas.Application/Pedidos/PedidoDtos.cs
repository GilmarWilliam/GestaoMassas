using System.ComponentModel.DataAnnotations;
using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Pedidos;

namespace GestaoMassas.Application.Pedidos;

public record FiltroPedidos : FiltroPaginado
{
    /// <summary>Parte do nome ou do telefone do cliente.</summary>
    public string? Cliente { get; init; }

    /// <summary>Vazio traz todos.</summary>
    public StatusPedido[]? Status { get; init; }

    /// <summary>Período da data de entrega, com os dois dias incluídos.</summary>
    public DateOnly? EntregaDe { get; init; }

    public DateOnly? EntregaAte { get; init; }
}

public record ItemPedidoRequest
{
    [Required(ErrorMessage = "Informe o produto.")]
    public int? ProdutoId { get; init; }

    [Required(ErrorMessage = "Informe a quantidade.")]
    public int? Quantidade { get; init; }

    [Required(ErrorMessage = "Informe o preço.")]
    public decimal? PrecoUnitario { get; init; }
}

public record SalvarPedidoRequest
{
    [Required(ErrorMessage = "Escolha o cliente.")]
    public int? ClienteId { get; init; }

    [Required(ErrorMessage = "Informe a data do pedido.")]
    public DateOnly? DataPedido { get; init; }

    [Required(ErrorMessage = "Informe a data de entrega.")]
    public DateOnly? DataEntregaPrevista { get; init; }

    [MaxLength(Pedido.TamanhoObservacoes, ErrorMessage = "As observações devem ter no máximo {1} caracteres.")]
    public string? Observacoes { get; init; }

    [Required(ErrorMessage = "Inclua ao menos um produto no pedido.")]
    public List<ItemPedidoRequest> Itens { get; init; } = [];
}

public record CriarPedidoRequest : SalvarPedidoRequest
{
    /// <summary>Gerada pela tela ao abrir o formulário. Repetir o envio não cria outro pedido.</summary>
    [Required(ErrorMessage = "Informe a chave da operação.")]
    public Guid? Chave { get; init; }
}

/// <summary>A versão é a recebida ao abrir o pedido. Se ele mudou desde então, a operação é recusada.</summary>
public record AtualizarPedidoRequest : SalvarPedidoRequest
{
    [Required(ErrorMessage = "Informe a versão do pedido.")]
    public int? Versao { get; init; }
}

public record VersaoRequest
{
    [Required(ErrorMessage = "Informe a versão do pedido.")]
    public int? Versao { get; init; }
}

public record ItemPedidoResponse(
    int ProdutoId, string ProdutoNome, int Quantidade, decimal PrecoUnitario, int QuantidadeEntregue,
    int QuantidadeCancelada)
{
    /// <summary>Rolos que ainda faltam entregar.</summary>
    public int Saldo => Quantidade - QuantidadeEntregue - QuantidadeCancelada;

    public decimal ValorTotal => Quantidade * PrecoUnitario;
}

public record PedidoResponse(
    int Id, TipoPedido Tipo, int? ClienteId, string ClienteNome, DateOnly DataPedido, DateOnly DataEntregaPrevista,
    StatusPedido Status, string? Observacoes, int Versao, IReadOnlyList<ItemPedidoResponse> Itens)
{
    /// <summary>Valor do que foi solicitado, mesmo que o pedido tenha sido cancelado.</summary>
    public decimal ValorTotal => Itens.Sum(x => x.ValorTotal);

    /// <summary>Valor sem o que foi cancelado.</summary>
    public decimal ValorEfetivo => Itens.Sum(x => (x.Quantidade - x.QuantidadeCancelada) * x.PrecoUnitario);
}
