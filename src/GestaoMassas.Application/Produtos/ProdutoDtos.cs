using System.ComponentModel.DataAnnotations;
using GestaoMassas.Domain.Cadastros;

namespace GestaoMassas.Application.Produtos;

/// <remarks>
/// Os números são opcionais no tipo para que um campo ausente seja recusado, e não lido como zero.
/// Os limites de valores ficam no Domain.
/// </remarks>
public record SalvarProdutoRequest
{
    [Required(ErrorMessage = "Informe o nome do produto.")]
    [MaxLength(Produto.TamanhoNome, ErrorMessage = "O nome deve ter no máximo {1} caracteres.")]
    public string Nome { get; init; } = "";

    [Required(ErrorMessage = "Informe o peso do produto.")]
    public int? PesoGramas { get; init; }

    [Required(ErrorMessage = "Informe o preço de venda.")]
    public decimal? PrecoVenda { get; init; }

    [Required(ErrorMessage = "Informe o estoque de segurança.")]
    public int? EstoqueSeguranca { get; init; }
}

public record AtualizarProdutoRequest : SalvarProdutoRequest
{
    [Required(ErrorMessage = "Informe se o produto está ativo.")]
    public bool? Ativo { get; init; }
}

public record ProdutoResponse(
    int Id, string Nome, int PesoGramas, decimal PrecoVenda, int EstoqueSeguranca, bool Ativo);
