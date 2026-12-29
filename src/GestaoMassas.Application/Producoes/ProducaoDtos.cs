using System.ComponentModel.DataAnnotations;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Producoes;

namespace GestaoMassas.Application.Producoes;

public record DiaRedistribuidoRequest
{
    [Required(ErrorMessage = "Informe o dia do plano.")]
    public int? DiaId { get; init; }

    [Required(ErrorMessage = "Informe as quantidades do dia.")]
    public List<QuantidadeRequest> Itens { get; init; } = [];
}

public record AvaliarProducaoRequest : IValidatableObject
{
    [Required(ErrorMessage = "Informe a data em que a massa foi produzida.")]
    public DateOnly? Data { get; init; }

    /// <summary>Dia do plano que foi feito. Vazio na produção fora de um plano.</summary>
    public int? DiaId { get; init; }

    [Required(ErrorMessage = "Informe as quantidades produzidas.")]
    public List<QuantidadeRequest> Itens { get; init; } = [];

    /// <summary>Para onde vai o dia previsto que ocupava a data em que se produziu outro dia do plano.</summary>
    public DateOnly? NovaDataDoOutroDia { get; init; }

    /// <summary>Nova divisão dos dias que faltam no plano. Vazio mantém como estava.</summary>
    public List<DiaRedistribuidoRequest>? Redistribuicao { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Redistribuicao is null)
            yield break;

        if (DiaId is null)
            yield return new ValidationResult(
                "Só é possível redistribuir os dias de um plano.", [nameof(Redistribuicao)]);

        if (Redistribuicao.DistinctBy(x => x.DiaId).Count() != Redistribuicao.Count)
            yield return new ValidationResult("O mesmo dia aparece duas vezes.", [nameof(Redistribuicao)]);
    }
}

public record RegistrarProducaoRequest : AvaliarProducaoRequest
{
    /// <summary>Gerada pela tela ao abrir o formulário. Repetir o envio não repete a entrada no estoque.</summary>
    [Required(ErrorMessage = "Informe a chave da operação.")]
    public Guid? Chave { get; init; }

    [MaxLength(Producao.TamanhoObservacao, ErrorMessage = "A observação deve ter no máximo {1} caracteres.")]
    public string? Observacao { get; init; }
}

public record EstornarProducaoRequest
{
    [Required(ErrorMessage = "Informe o motivo.")]
    [MaxLength(EstoqueMovimentacao.TamanhoMotivo, ErrorMessage = "O motivo deve ter no máximo {1} caracteres.")]
    public string Motivo { get; init; } = "";

    /// <summary>Obrigatória quando o dia volta para o plano e a data original já passou ou foi ocupada.</summary>
    public DateOnly? NovaData { get; init; }
}

public record ProdutoDaProducaoResponse(int Id, string Nome, int PesoGramas);

public record DiaAbertoResponse(
    int Id, int PlanejamentoId, DateOnly Data, bool Atrasado, int CapacidadeDiaGramas,
    IReadOnlyList<QuantidadeResponse> Itens);

/// <param name="ProducaoNaData">Produção já registrada na data, que impede outra.</param>
/// <param name="CapacidadeDiaGramas">Vale para a produção fora de um plano.</param>
/// <param name="Dias">Dias previstos em planos em aberto, por data.</param>
public record FormularioDaProducaoResponse(
    DateOnly Hoje, DateOnly Data, int? ProducaoNaData, int CapacidadeDiaGramas,
    IReadOnlyList<ProdutoDaProducaoResponse> Produtos, IReadOnlyList<DiaAbertoResponse> Dias,
    IReadOnlyList<DateOnly> DatasOcupadas);

/// <param name="PrecisaRedistribuir">Os dias que faltam não fecham mais a meta do plano.</param>
/// <param name="Proposta">Vazia se não for preciso redistribuir ou se os pesos não permitirem uma divisão exata.</param>
/// <param name="Pedidos">Pedidos que ficam pior do que estavam antes de registrar.</param>
public record AvaliacaoDaProducaoResponse(
    bool PrecisaRedistribuir, IReadOnlyList<DiaAbertoResponse> Proposta,
    IReadOnlyList<PedidoAfetadoResponse> Pedidos, IReadOnlyList<SobraResponse> Sobras);

public record ProducaoResumoResponse(
    int Id, DateOnly Data, StatusProducao Status, int? PlanejamentoId, IReadOnlyList<QuantidadeResponse> Itens);

/// <param name="DataPrevista">Data do dia do plano que foi realizado.</param>
/// <param name="VoltaAoPlano">Se estornada, o dia volta a ser previsto no plano.</param>
/// <param name="PrecisaDeNovaData">Ao estornar, será preciso dizer em que data o dia do plano será refeito.</param>
public record ProducaoResponse(
    int Id, DateOnly Data, StatusProducao Status, int PesoTotalGramas, IReadOnlyList<QuantidadeResponse> Itens,
    string? Observacao, DateTime CriadoEm, DateTime? EstornadaEm, string? MotivoEstorno,
    int? PlanejamentoId, DateOnly? DataPrevista, bool VoltaAoPlano, bool PrecisaDeNovaData);

/// <summary>Pedido que já pode ser separado, porque o estoque atende todos os seus itens.</summary>
public record PedidoCobertoResponse(
    int PedidoId, int Versao, string ClienteNome, DateOnly DataEntrega, IReadOnlyList<QuantidadeResponse> Itens);
