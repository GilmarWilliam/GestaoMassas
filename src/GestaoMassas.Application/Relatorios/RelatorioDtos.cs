using System.ComponentModel.DataAnnotations;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Domain.Pedidos;

namespace GestaoMassas.Application.Relatorios;

/// <summary>Período com os dois dias incluídos.</summary>
public record FiltroPeriodo : IValidatableObject
{
    /// <summary>O relatório vem inteiro, sem páginas. O limite evita consultas grandes demais.</summary>
    private const int MaximoDeDias = 366;

    [Required(ErrorMessage = "Informe a data inicial.")]
    public DateOnly? De { get; init; }

    [Required(ErrorMessage = "Informe a data final.")]
    public DateOnly? Ate { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (De > Ate)
            yield return new ValidationResult("A data final deve ser igual ou depois da inicial.", [nameof(Ate)]);
        else if (Ate?.DayNumber - De?.DayNumber >= MaximoDeDias)
            yield return new ValidationResult("O período deve ter no máximo 1 ano.", [nameof(Ate)]);
    }
}

public enum DataDoRelatorio
{
    Pedido,
    Entrega
}

public record FiltroRelatorioPedidos : FiltroPeriodo
{
    /// <summary>Data a que o período se refere.</summary>
    [EnumDataType(typeof(DataDoRelatorio), ErrorMessage = "Escolha a data do relatório.")]
    public DataDoRelatorio Por { get; init; }

    /// <summary>Parte do nome ou do telefone do cliente.</summary>
    public string? Cliente { get; init; }

    /// <summary>Vazio traz todos.</summary>
    public StatusPedido[]? Status { get; init; }
}

public record FiltroRelatorioMovimentacoes : FiltroPeriodo
{
    public int? ProdutoId { get; init; }
}

public record TotalPedidoResponse(
    int ProdutoId, string ProdutoNome, int Quantidade, int QuantidadeEntregue, int QuantidadeCancelada, int Saldo);

/// <param name="ValorTotal">Tudo o que foi pedido, inclusive o que foi cancelado.</param>
public record RelatorioPedidosResponse(
    IReadOnlyList<PedidoResponse> Pedidos, IReadOnlyList<TotalPedidoResponse> Totais, decimal ValorTotal,
    decimal ValorEfetivo);

public record ProducaoDoRelatorioResponse(
    int Id, DateOnly Data, int? PlanejamentoId, int PesoTotalGramas, IReadOnlyList<QuantidadeResponse> Itens);

public record TotalProducaoResponse(int ProdutoId, string ProdutoNome, int Quantidade, long PesoGramas);

public record RelatorioProducaoResponse(
    IReadOnlyList<ProducaoDoRelatorioResponse> Producoes, IReadOnlyList<TotalProducaoResponse> Totais,
    long PesoTotalGramas);

public record TotalMovimentacaoResponse(int ProdutoId, string ProdutoNome, int Entradas, int Saidas);

public record RelatorioMovimentacoesResponse(
    IReadOnlyList<MovimentacaoResponse> Movimentacoes, IReadOnlyList<TotalMovimentacaoResponse> Totais);
