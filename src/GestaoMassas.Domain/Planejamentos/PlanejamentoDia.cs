namespace GestaoMassas.Domain.Planejamentos;

public enum StatusPlanejamentoDia
{
    Previsto,
    Realizado,
    Dispensado
}

public class PlanejamentoDia
{
    private readonly List<PlanejamentoDiaItem> _itens = [];

    public int Id { get; private set; }
    public int PlanejamentoId { get; private set; }
    public DateOnly DataPrevista { get; private set; }
    public StatusPlanejamentoDia Status { get; private set; }
    public IReadOnlyCollection<PlanejamentoDiaItem> Itens => _itens;

    private PlanejamentoDia() { }

    internal PlanejamentoDia(DiaProposto dia)
    {
        DataPrevista = dia.Data;
        _itens.AddRange(dia.Quantidades.Select(x => new PlanejamentoDiaItem(x.Key, x.Value)));
    }

    /// <summary>Não é gravado: muda sozinho na virada do dia. Um dia atrasado não cobre pedidos.</summary>
    public bool Atrasado(DateOnly hoje) => Status == StatusPlanejamentoDia.Previsto && DataPrevista < hoje;

    internal void Reagendar(DateOnly data) => DataPrevista = data;

    internal void Realizar() => Status = StatusPlanejamentoDia.Realizado;

    /// <summary>A produção foi estornada e o dia precisa ser feito de novo.</summary>
    internal void VoltarAPrevisto(DateOnly data) => (Status, DataPrevista) = (StatusPlanejamentoDia.Previsto, data);

    internal void Redistribuir(IReadOnlyDictionary<int, int> quantidades)
    {
        _itens.RemoveAll(x => !quantidades.ContainsKey(x.ProdutoId));

        foreach (var (produto, quantidade) in quantidades)
        {
            if (_itens.Find(x => x.ProdutoId == produto) is { } item)
                item.Alterar(quantidade);
            else
                _itens.Add(new PlanejamentoDiaItem(produto, quantidade));
        }
    }

    internal void Dispensar() => Status = StatusPlanejamentoDia.Dispensado;
}

public class PlanejamentoDiaItem
{
    public int Id { get; private set; }
    public int PlanejamentoDiaId { get; private set; }
    public int ProdutoId { get; private set; }
    public int Quantidade { get; private set; }

    private PlanejamentoDiaItem() { }

    internal PlanejamentoDiaItem(int produtoId, int quantidade)
    {
        ProdutoId = produtoId;
        Quantidade = quantidade;
    }

    internal void Alterar(int quantidade) => Quantidade = quantidade;
}
