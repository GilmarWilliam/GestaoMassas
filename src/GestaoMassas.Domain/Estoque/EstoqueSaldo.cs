using GestaoMassas.Domain.Comum;

namespace GestaoMassas.Domain.Estoque;

/// <summary>Rolos prontos de um produto. O saldo só muda junto com a criação de uma movimentação.</summary>
public class EstoqueSaldo
{
    // Limite técnico: evita erros de digitação absurdos.
    public const int QuantidadeMaxima = 100_000;

    public int ProdutoId { get; private set; }
    public int Quantidade { get; private set; }

    private EstoqueSaldo() { }

    public EstoqueSaldo(int produtoId) => ProdutoId = produtoId;

    public EstoqueMovimentacao Movimentar(OrigemMovimentacao origem, int quantidade, string motivo, int usuarioId,
        int? producaoId = null, int? entregaId = null)
    {
        if (quantidade is <= 0 or > QuantidadeMaxima)
            throw new RegraNegocioException("A quantidade deve estar entre 1 e 100.000 rolos.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new RegraNegocioException("Informe o motivo.");

        var tipo = origem is OrigemMovimentacao.AjusteNegativo or OrigemMovimentacao.Perda
                or OrigemMovimentacao.EstornoProducao or OrigemMovimentacao.Entrega or OrigemMovimentacao.VendaBalcao
            ? TipoMovimentacao.Saida
            : TipoMovimentacao.Entrada;

        if (tipo == TipoMovimentacao.Saida && quantidade > Quantidade)
            throw new RegraNegocioException(
                $"O estoque não pode ficar negativo. Quantidade disponível: {Quantidade}.");

        Quantidade += tipo == TipoMovimentacao.Entrada ? quantidade : -quantidade;

        return new EstoqueMovimentacao(
            ProdutoId, tipo, origem, quantidade, Quantidade, motivo, usuarioId, producaoId, entregaId);
    }

    /// <summary>Iguala o saldo ao que foi contado, registrando a diferença como ajuste.</summary>
    public EstoqueMovimentacao CorrigirPelaContagem(int quantidadeContada, string motivo, int usuarioId)
    {
        if (quantidadeContada is < 0 or > QuantidadeMaxima)
            throw new RegraNegocioException("A quantidade contada deve estar entre 0 e 100.000 rolos.");

        var diferenca = quantidadeContada - Quantidade;

        if (diferenca == 0)
            throw new RegraNegocioException("A quantidade contada é igual ao saldo. Não há o que corrigir.");

        return Movimentar(
            diferenca > 0 ? OrigemMovimentacao.AjustePositivo : OrigemMovimentacao.AjusteNegativo,
            Math.Abs(diferenca), motivo, usuarioId);
    }
}
