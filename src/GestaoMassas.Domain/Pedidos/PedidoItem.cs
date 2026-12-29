using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Comum;

namespace GestaoMassas.Domain.Pedidos;

/// <summary>Produto, quantidade e preço informados ao registrar ou editar um pedido.</summary>
public record ItemSolicitado(int ProdutoId, int Quantidade, decimal PrecoUnitario);

public class PedidoItem
{
    // Limite técnico, contra erro de digitação.
    public const int QuantidadeMaxima = 100_000;

    public int Id { get; private set; }
    public int PedidoId { get; private set; }
    public int ProdutoId { get; private set; }
    public Produto Produto { get; private set; } = null!;

    /// <summary>Pertence ao pedido: mudar o preço do produto não o altera.</summary>
    public decimal PrecoUnitario { get; private set; }

    public int QuantidadeSolicitada { get; private set; }
    public int QuantidadeEntregue { get; private set; }
    public int QuantidadeCancelada { get; private set; }

    /// <summary>Rolos que ainda faltam entregar.</summary>
    public int Saldo => QuantidadeSolicitada - QuantidadeEntregue - QuantidadeCancelada;

    private PedidoItem() { }

    internal PedidoItem(ItemSolicitado item)
    {
        ProdutoId = item.ProdutoId;
        Alterar(item, precoTravado: false);
    }

    internal void Alterar(ItemSolicitado item, bool precoTravado)
    {
        if (item.Quantidade is <= 0 or > QuantidadeMaxima)
            throw new RegraNegocioException("A quantidade deve estar entre 1 e 100.000 rolos.");

        if (item.PrecoUnitario is < 0 or > Produto.PrecoMaximo)
            throw new RegraNegocioException("O preço não pode ser negativo nem maior que R$ 999.999,99.");

        if (decimal.Round(item.PrecoUnitario, 2) != item.PrecoUnitario)
            throw new RegraNegocioException("O preço deve ter no máximo duas casas decimais.");

        if (precoTravado && item.PrecoUnitario != PrecoUnitario)
            throw new RegraNegocioException("O preço não pode mudar depois da primeira entrega.");

        if (item.Quantidade < QuantidadeEntregue + QuantidadeCancelada)
            throw new RegraNegocioException(
                $"A quantidade não pode ser menor que {QuantidadeEntregue + QuantidadeCancelada}, que já foi entregue ou cancelada.");

        QuantidadeSolicitada = item.Quantidade;
        PrecoUnitario = item.PrecoUnitario;
    }

    internal void Entregar(int quantidade)
    {
        if (quantidade <= 0)
            throw new RegraNegocioException("A quantidade entregue deve ser maior que zero.");

        if (quantidade > Saldo)
            throw new RegraNegocioException(
                $"A entrega não pode passar do que falta no pedido: você informou {quantidade} e faltam {Saldo}.");

        QuantidadeEntregue += quantidade;
    }

    internal void EstornarEntrega(int quantidade) => QuantidadeEntregue -= quantidade;

    internal void CancelarSaldo() => QuantidadeCancelada += Saldo;
}
