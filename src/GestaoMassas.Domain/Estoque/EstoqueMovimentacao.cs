using GestaoMassas.Domain.Cadastros;

namespace GestaoMassas.Domain.Estoque;

public enum TipoMovimentacao
{
    Entrada,
    Saida
}

/// <summary>O que causou a movimentação.</summary>
public enum OrigemMovimentacao
{
    EstoqueInicial,
    AjustePositivo,
    AjusteNegativo,
    Perda,
    Producao,
    EstornoProducao,
    Entrega,
    EstornoEntrega,
    VendaBalcao,
    EstornoVendaBalcao
}

/// <summary>Registro definitivo do histórico: nunca é alterado nem excluído. Só o saldo o cria.</summary>
public class EstoqueMovimentacao
{
    public const int TamanhoMotivo = 300;

    public int Id { get; private set; }
    public int ProdutoId { get; private set; }
    public Produto Produto { get; private set; } = null!;
    public DateTime DataHora { get; private set; }
    public TipoMovimentacao Tipo { get; private set; }
    public OrigemMovimentacao Origem { get; private set; }

    /// <summary>Sempre positiva. O tipo diz se entrou ou saiu.</summary>
    public int Quantidade { get; private set; }

    public int SaldoApos { get; private set; }
    public string Motivo { get; private set; } = "";
    public int UsuarioId { get; private set; }

    /// <summary>Preenchido nas origens Producao e EstornoProducao.</summary>
    public int? ProducaoId { get; private set; }

    /// <summary>Preenchido nas origens de entrega e de venda de balcão.</summary>
    public int? EntregaId { get; private set; }

    private EstoqueMovimentacao() { }

    internal EstoqueMovimentacao(int produtoId, TipoMovimentacao tipo, OrigemMovimentacao origem,
        int quantidade, int saldoApos, string motivo, int usuarioId, int? producaoId, int? entregaId)
    {
        ProdutoId = produtoId;
        DataHora = DateTime.UtcNow;
        Tipo = tipo;
        Origem = origem;
        Quantidade = quantidade;
        SaldoApos = saldoApos;
        Motivo = motivo.Trim();
        UsuarioId = usuarioId;
        ProducaoId = producaoId;
        EntregaId = entregaId;
    }
}
