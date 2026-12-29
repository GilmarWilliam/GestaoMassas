using System.ComponentModel.DataAnnotations;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Domain.Entregas;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Pedidos;

namespace GestaoMassas.Application.Entregas;

public record AvaliarSaidaRequest
{
    /// <summary>Vazio na venda de balcão.</summary>
    public int? PedidoId { get; init; }

    [Required(ErrorMessage = "Informe as quantidades.")]
    public List<QuantidadeRequest> Itens { get; init; } = [];
}

public record RegistrarEntregaRequest
{
    /// <summary>Gerada pela tela ao abrir o formulário. Repetir o envio não repete a baixa.</summary>
    [Required(ErrorMessage = "Informe a chave da operação.")]
    public Guid? Chave { get; init; }

    /// <summary>A recebida ao abrir o pedido. Se ele mudou desde então, a entrega é recusada.</summary>
    [Required(ErrorMessage = "Informe a versão do pedido.")]
    public int? Versao { get; init; }

    [Required(ErrorMessage = "Informe a data da entrega.")]
    public DateOnly? Data { get; init; }

    [Required(ErrorMessage = "Informe as quantidades entregues.")]
    public List<QuantidadeRequest> Itens { get; init; } = [];

    [MaxLength(Entrega.TamanhoObservacao, ErrorMessage = "A observação deve ter no máximo {1} caracteres.")]
    public string? Observacao { get; init; }
}

public record VenderNoBalcaoRequest
{
    /// <summary>Gerada pela tela ao abrir o formulário. Repetir o envio não repete a venda.</summary>
    [Required(ErrorMessage = "Informe a chave da operação.")]
    public Guid? Chave { get; init; }

    [MaxLength(Pedido.TamanhoComprador, ErrorMessage = "O nome deve ter no máximo {1} caracteres.")]
    public string? Comprador { get; init; }

    [Required(ErrorMessage = "Informe os produtos vendidos.")]
    public List<ItemPedidoRequest> Itens { get; init; } = [];
}

public record EstornarEntregaRequest
{
    [Required(ErrorMessage = "Informe o motivo.")]
    [MaxLength(EstoqueMovimentacao.TamanhoMotivo, ErrorMessage = "O motivo deve ter no máximo {1} caracteres.")]
    public string Motivo { get; init; } = "";
}

public record EntregaResponse(
    int Id, int PedidoId, TipoPedido Tipo, string ClienteNome, DateOnly Data, StatusEntrega Status,
    string? Observacao, DateTime CriadoEm, DateTime? EstornadaEm, string? MotivoEstorno,
    IReadOnlyList<QuantidadeResponse> Itens);
