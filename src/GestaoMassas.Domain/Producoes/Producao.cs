using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Comum;

namespace GestaoMassas.Domain.Producoes;

public enum StatusProducao
{
    Confirmada,
    Estornada
}

/// <summary>
/// Massa produzida em uma data, com exatamente a capacidade do dia. Só pode haver uma confirmada por data.
/// Nunca é alterada: para corrigir, estorna-se e registra-se de novo.
/// </summary>
public class Producao
{
    public const int TamanhoObservacao = 500;

    private readonly List<ProducaoItem> _itens = [];

    public int Id { get; private set; }

    /// <summary>Dia do plano que foi realizado. Vazio na produção feita fora de um plano.</summary>
    public int? PlanejamentoDiaId { get; private set; }

    public DateOnly DataProducao { get; private set; }

    /// <summary>Copiada do plano ou da configuração, para que mudanças futuras não alterem o histórico.</summary>
    public int CapacidadeDiaGramas { get; private set; }

    public int PesoTotalGramas { get; private set; }
    public StatusProducao Status { get; private set; }
    public string? Observacao { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public int CriadoPorId { get; private set; }
    public DateTime? EstornadaEm { get; private set; }
    public int? EstornadaPorId { get; private set; }
    public string? MotivoEstorno { get; private set; }

    public IReadOnlyCollection<ProducaoItem> Itens => _itens;

    private Producao() { }

    public Producao(DateOnly data, int? planejamentoDiaId, int capacidadeDiaGramas,
        IReadOnlyDictionary<int, int> quantidades, IReadOnlyDictionary<int, ProdutoDoCalculo> produtos,
        string? observacao, DateOnly hoje, int criadoPorId)
    {
        if (data > hoje)
            throw new RegraNegocioException("A produção só pode ser registrada no dia em que foi feita ou depois.");

        PesoDoDia.Exigir(quantidades, produtos, capacidadeDiaGramas, data);

        DataProducao = data;
        PlanejamentoDiaId = planejamentoDiaId;
        CapacidadeDiaGramas = PesoTotalGramas = capacidadeDiaGramas;
        Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
        CriadoEm = DateTime.UtcNow;
        CriadoPorId = criadoPorId;
        _itens.AddRange(quantidades.Select(x => new ProducaoItem(produtos[x.Key], x.Value)));
    }

    public void Estornar(string motivo, int usuarioId)
    {
        if (Status == StatusProducao.Estornada)
            throw new RegraNegocioException("Esta produção já foi estornada.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new RegraNegocioException("Informe o motivo.");

        Status = StatusProducao.Estornada;
        EstornadaEm = DateTime.UtcNow;
        EstornadaPorId = usuarioId;
        MotivoEstorno = motivo.Trim();
    }
}

public class ProducaoItem
{
    public int Id { get; private set; }
    public int ProducaoId { get; private set; }
    public int ProdutoId { get; private set; }
    public int PesoUnitarioGramas { get; private set; }
    public int Quantidade { get; private set; }

    private ProducaoItem() { }

    internal ProducaoItem(ProdutoDoCalculo produto, int quantidade)
    {
        ProdutoId = produto.ProdutoId;
        PesoUnitarioGramas = produto.PesoGramas;
        Quantidade = quantidade;
    }
}
