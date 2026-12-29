using System.ComponentModel.DataAnnotations;
using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;

namespace GestaoMassas.Application.Planejamentos;

public record FiltroPlanejamentos : FiltroPaginado
{
    /// <summary>Vazio traz todos.</summary>
    public StatusPlanejamento? Status { get; init; }
}

public record FiltroSimulacao : IValidatableObject
{
    /// <summary>Obrigatória em um plano novo. No ajuste, vale a do plano.</summary>
    public DateOnly? DataLimite { get; init; }

    /// <summary>Vazio usa o mínimo para atender os pedidos.</summary>
    [Range(0, 366, ErrorMessage = "Informe entre 0 e 366 dias.")]
    public int? Dias { get; init; }

    /// <summary>Plano que está sendo ajustado.</summary>
    public int? PlanejamentoId { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DataLimite is null && PlanejamentoId is null)
            yield return new ValidationResult("Informe até qual data de entrega planejar.", [nameof(DataLimite)]);
    }
}

public record QuantidadeRequest
{
    [Required(ErrorMessage = "Informe o produto.")]
    public int? ProdutoId { get; init; }

    [Required(ErrorMessage = "Informe a quantidade.")]
    [Range(0, 1_000_000, ErrorMessage = "Confira as quantidades.")]
    public int? Quantidade { get; init; }
}

public record DiaRequest
{
    [Required(ErrorMessage = "Informe a data de produção.")]
    public DateOnly? Data { get; init; }

    [Required(ErrorMessage = "Informe as quantidades do dia.")]
    public List<QuantidadeRequest> Itens { get; init; } = [];
}

public record AvaliarRequest
{
    public DateOnly? DataLimite { get; init; }
    public int? PlanejamentoId { get; init; }

    [Required(ErrorMessage = "Inclua ao menos um dia de produção.")]
    public List<DiaRequest> Dias { get; init; } = [];
}

public abstract record SalvarPlanejamentoRequest
{
    [MaxLength(Planejamento.TamanhoObservacao, ErrorMessage = "A observação deve ter no máximo {1} caracteres.")]
    public string? Observacao { get; init; }

    [Required(ErrorMessage = "Inclua ao menos um dia de produção.")]
    public List<DiaRequest> Dias { get; init; } = [];

    /// <summary>Necessidade dos pedidos que a tela mostrava. Se mudou, a confirmação é recusada.</summary>
    [Required(ErrorMessage = "Informe a necessidade conferida.")]
    public List<QuantidadeRequest> NecessidadeConferida { get; init; } = [];
}

public record ConfirmarPlanejamentoRequest : SalvarPlanejamentoRequest
{
    /// <summary>Gerada pela tela ao abrir o formulário. Repetir o envio não cria outro plano.</summary>
    [Required(ErrorMessage = "Informe a chave da operação.")]
    public Guid? Chave { get; init; }

    [Required(ErrorMessage = "Informe até qual data de entrega planejar.")]
    public DateOnly? DataLimite { get; init; }
}

public record AjustarPlanejamentoRequest : SalvarPlanejamentoRequest
{
    [Required(ErrorMessage = "Informe a versão do plano.")]
    public int? Versao { get; init; }
}

public record VersaoPlanejamentoRequest
{
    [Required(ErrorMessage = "Informe a versão do plano.")]
    public int? Versao { get; init; }
}

public record ReagendarRequest : VersaoPlanejamentoRequest
{
    [Required(ErrorMessage = "Informe a nova data.")]
    public DateOnly? NovaData { get; init; }
}

public record QuantidadeResponse(int ProdutoId, string ProdutoNome, int Quantidade);

/// <param name="Demanda">Rolos a entregar nos pedidos considerados.</param>
/// <param name="JaPlanejado">Rolos em dias ainda por vir de outros planos.</param>
public record NecessidadeResponse(
    int ProdutoId, string ProdutoNome, int PesoGramas, int Demanda, int Estoque, int JaPlanejado,
    int Obrigatoria, int EstoqueSeguranca, int Reposicao);

public record PedidoResumoResponse(int PedidoId, string ClienteNome, DateOnly DataEntrega);

public record DiaSugeridoResponse(DateOnly Data, IReadOnlyList<QuantidadeResponse> Itens);

/// <param name="Dias">Vazio quando nenhum dia foi escolhido ou quando não há distribuição de peso exato.</param>
/// <param name="PedidosDepois">Pedidos sem cobertura com entrega após a data limite. Não entram neste plano.</param>
public record SimulacaoResponse(
    DateOnly Hoje, DateOnly DataLimite, int CapacidadeDiaGramas, IReadOnlyList<DayOfWeek> DiasDeProducao,
    IReadOnlyList<DateOnly> DatasOcupadas, IReadOnlyList<NecessidadeResponse> Produtos,
    int DiasMinimos, int DiasParaMeta, int DiasEscolhidos, bool SemDistribuicaoExata,
    IReadOnlyList<DiaSugeridoResponse> Dias, IReadOnlyList<PedidoResumoResponse> Pedidos,
    IReadOnlyList<PedidoResumoResponse> PedidosDepois, bool HaDiasAtrasados);

public record PedidoAfetadoResponse(
    int PedidoId, string ClienteNome, DateOnly DataEntrega, string ProdutoNome, int Falta, int DiasDeAtraso);

/// <param name="Sobra">Rolos que restam depois de atender os pedidos.</param>
public record SobraResponse(int ProdutoId, string ProdutoNome, int Sobra, int EstoqueSeguranca);

public record AvaliacaoResponse(
    IReadOnlyList<PedidoAfetadoResponse> Pedidos, IReadOnlyList<SobraResponse> Sobras);

/// <param name="Itens">O previsto ou, no dia realizado, o que foi de fato produzido.</param>
public record DiaResponse(
    int Id, DateOnly Data, StatusPlanejamentoDia Status, bool Atrasado, IReadOnlyList<QuantidadeResponse> Itens,
    int? ProducaoId, DateOnly? ProduzidoEm);

public record PlanejamentoResumoResponse(
    int Id, DateOnly DataLimite, StatusPlanejamento Status, IReadOnlyList<DiaResponse> Dias,
    IReadOnlyList<QuantidadeResponse> Totais);

/// <param name="Restante">Rolos que faltam produzir para cumprir a meta.</param>
/// <param name="Planejado">Rolos nos dias previstos de hoje em diante.</param>
/// <param name="NecessidadeAgora">O que os pedidos precisam deste plano, recalculado neste momento.</param>
public record ProdutoDoPlanoResponse(
    int ProdutoId, string ProdutoNome, int Meta, int Produzido, int Restante, int Planejado, 
    int NecessidadeNaConfirmacao, int NecessidadeAgora);

public record CoberturaResponse(
    int PedidoId, string ClienteNome, DateOnly DataEntrega, StatusPedido Status, int ProdutoId, string ProdutoNome,
    int Saldo, int DoEstoque, int DaProducao, int Falta, int DiasDeAtraso, DateOnly? UltimaProducao,
    SituacaoDaCobertura Situacao);

/// <param name="PrecisaRedistribuir">Os dias que faltam não fecham a meta, porque se produziu diferente do previsto.</param>
/// <param name="Cobertura">Situação atual dos pedidos do plano que ainda têm o que entregar.</param>
public record PlanejamentoResponse(
    int Id, DateOnly DataLimite, int CapacidadeDiaGramas, StatusPlanejamento Status, string? Observacao, int Versao,
    bool PrecisaRedistribuir, IReadOnlyList<DiaResponse> Dias, IReadOnlyList<ProdutoDoPlanoResponse> Produtos,
    IReadOnlyList<CoberturaResponse> Cobertura);
