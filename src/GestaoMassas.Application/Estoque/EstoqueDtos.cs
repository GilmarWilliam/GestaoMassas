using System.ComponentModel.DataAnnotations;
using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Estoque;

namespace GestaoMassas.Application.Estoque;

public record FiltroMovimentacoes : FiltroPaginado
{
    public int? ProdutoId { get; init; }
}

public enum TipoLancamento
{
    EstoqueInicial,

    /// <summary>A quantidade é a contada; o sistema calcula a diferença.</summary>
    Contagem,

    AjustePositivo,
    AjusteNegativo,
    Perda
}

public record LancamentoRequest : IValidatableObject
{
    /// <summary>Gerada pela tela ao abrir o formulário. Repetir o envio não repete o lançamento.</summary>
    [Required(ErrorMessage = "Informe a chave da operação.")]
    public Guid? Chave { get; init; }

    [Required(ErrorMessage = "Informe o produto.")]
    public int? ProdutoId { get; init; }

    [Required(ErrorMessage = "Escolha o que aconteceu.")]
    [EnumDataType(typeof(TipoLancamento), ErrorMessage = "Escolha o que aconteceu.")]
    public TipoLancamento? Tipo { get; init; }

    [Required(ErrorMessage = "Informe a quantidade.")]
    public int? Quantidade { get; init; }

    [Required(ErrorMessage = "Informe o motivo.")]
    [MaxLength(EstoqueMovimentacao.TamanhoMotivo, ErrorMessage = "O motivo deve ter no máximo {1} caracteres.")]
    public string Motivo { get; init; } = "";

    /// <summary>Saldo que a pessoa via ao contar. Se mudou desde então, a contagem é recusada.</summary>
    public int? SaldoConferido { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Tipo == TipoLancamento.Contagem && SaldoConferido is null)
            yield return new ValidationResult("Informe o saldo conferido.", [nameof(SaldoConferido)]);
    }
}

/// <param name="PossuiHistorico">Falso enquanto o estoque inicial ainda pode ser informado.</param>
public record SaldoResponse(
    int ProdutoId, string ProdutoNome, int PesoGramas, bool ProdutoAtivo, int EstoqueSeguranca, int Quantidade,
    bool PossuiHistorico)
{
    /// <summary>Só um alerta: o estoque de segurança é uma meta e não bloqueia nada.</summary>
    public bool AbaixoDaSeguranca => ProdutoAtivo && Quantidade < EstoqueSeguranca;
}

public record MovimentacaoResponse(
    int Id, int ProdutoId, string ProdutoNome, DateTime DataHora, TipoMovimentacao Tipo, OrigemMovimentacao Origem,
    int Quantidade, int SaldoApos, string Motivo);
