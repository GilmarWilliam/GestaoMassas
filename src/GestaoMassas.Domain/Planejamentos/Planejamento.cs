using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Comum;

namespace GestaoMassas.Domain.Planejamentos;

public enum StatusPlanejamento
{
    Confirmado,

    /// <summary>O último dia foi produzido.</summary>
    Realizado,

    /// <summary>Parte foi produzida e o restante, dispensado.</summary>
    Encerrado,

    /// <summary>Nada foi produzido.</summary>
    Cancelado
}

/// <summary>Quantidades de cada produto a fazer em uma data.</summary>
public record DiaProposto(DateOnly Data, IReadOnlyDictionary<int, int> Quantidades);

/// <summary>
/// Plano de produção confirmado. Não altera o estoque: só a produção realizada faz isso.
/// </summary>
public class Planejamento
{
    public const int TamanhoObservacao = 500;

    private readonly List<PlanejamentoItem> _itens = [];
    private readonly List<PlanejamentoDia> _dias = [];
    private readonly List<PlanejamentoPedido> _pedidos = [];

    public int Id { get; private set; }
    public DateOnly DataLimite { get; private set; }

    /// <summary>Copiada da configuração ao confirmar.</summary>
    public int CapacidadeDiaGramas { get; private set; }

    public StatusPlanejamento Status { get; private set; }
    public string? Observacao { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public int CriadoPorId { get; private set; }

    /// <summary>Última confirmação ou ajuste. Define a ordem dos planos no cálculo de cobertura.</summary>
    public DateTime RevisadoEm { get; private set; }

    public int Versao { get; private set; }

    public IReadOnlyCollection<PlanejamentoItem> Itens => _itens;
    public IReadOnlyCollection<PlanejamentoDia> Dias => _dias;

    /// <summary>Pedidos que o plano se comprometeu a atender.</summary>
    public IReadOnlyCollection<PlanejamentoPedido> Pedidos => _pedidos;

    private Planejamento() { }

    public Planejamento(DateOnly dataLimite, int capacidadeDiaGramas, string? observacao,
        IReadOnlyCollection<Necessidade> necessidades, IReadOnlyCollection<DiaProposto> dias,
        IEnumerable<int> pedidos, DateOnly hoje, int criadoPorId)
    {
        DataLimite = dataLimite;
        CapacidadeDiaGramas = capacidadeDiaGramas;
        CriadoEm = DateTime.UtcNow;
        CriadoPorId = criadoPorId;
        Ajustar(observacao, necessidades, dias, pedidos, new Dictionary<int, int>(), hoje);
    }

    /// <summary>Refaz os dias previstos. Vale também para a primeira confirmação.</summary>
    /// <param name="produzido">Rolos já feitos nos dias realizados deste plano.</param>
    public void Ajustar(string? observacao, IReadOnlyCollection<Necessidade> necessidades,
        IReadOnlyCollection<DiaProposto> dias, IEnumerable<int> pedidos, IReadOnlyDictionary<int, int> produzido,
        DateOnly hoje)
    {
        ExigirEmAberto();
        Validar(necessidades, dias, hoje);

        Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();

        _dias.RemoveAll(x => x.Status == StatusPlanejamentoDia.Previsto);
        _dias.AddRange(dias.Select(x => new PlanejamentoDia(x)));

        _itens.RemoveAll(item => !produzido.ContainsKey(item.ProdutoId)
            && necessidades.All(x => x.Produto.ProdutoId != item.ProdutoId));

        foreach (var necessidade in necessidades)
            ObterItem(necessidade.Produto).Necessidade(necessidade);

        AtualizarMetas(produzido);

        _pedidos.AddRange(pedidos.Except(_pedidos.Select(x => x.PedidoId)).Select(x => new PlanejamentoPedido(x)));

        RevisadoEm = DateTime.UtcNow;
        Versao++;
    }

    public void Reagendar(int diaId, DateOnly novaData, DateOnly hoje)
    {
        ExigirEmAberto();
        ExigirDataAtual(novaData, hoje);

        ExigirDataLivre(diaId, novaData);
        ObterPrevisto(diaId).Reagendar(novaData);
        Versao++;
    }

    /// <summary>Tira o dia do plano. Sem nenhum dia restante, o plano termina.</summary>
    public void Dispensar(int diaId)
    {
        ExigirEmAberto();
        var dia = ObterPrevisto(diaId);
        dia.Dispensar();

        if (Previstos.Any())
        {
            foreach (var item in dia.Itens)
                _itens.Find(x => x.ProdutoId == item.ProdutoId)?.ReduzirMeta(item.Quantidade);
        }
        else
        {
            EncerrarOuCancelar();
        }

        Versao++;
    }

    public void Cancelar()
    {
        ExigirEmAberto();

        foreach (var dia in Previstos)
            dia.Dispensar();

        EncerrarOuCancelar();
        Versao++;
    }

    private void EncerrarOuCancelar() =>
        Status = _dias.Exists(x => x.Status == StatusPlanejamentoDia.Realizado)
            ? StatusPlanejamento.Encerrado
            : StatusPlanejamento.Cancelado;

    /// <summary>Marca o dia como feito. O que foi produzido pode ser diferente do previsto.</summary>
    public void Realizar(int diaId, IEnumerable<ProdutoDoCalculo> produzidos)
    {
        ExigirEmAberto();
        ObterPrevisto(diaId).Realizar();

        // Um produto que não estava no plano passa a aparecer nele, com meta zero.
        foreach (var produto in produzidos)
            ObterItem(produto);

        if (!Previstos.Any())
            Status = StatusPlanejamento.Realizado;

        Versao++;
    }

    /// <summary>
    /// Desfaz um dia realizado, porque a produção foi estornada. Um plano encerrado antes do fim não reabre:
    /// nele, o dia passa a dispensado.
    /// </summary>
    public void DesfazerRealizacao(int diaId, DateOnly novaData, DateOnly hoje)
    {
        var dia = _dias.Find(x => x.Id == diaId && x.Status == StatusPlanejamentoDia.Realizado)
            ?? throw new RegraNegocioException("Este dia não está realizado no plano.");

        if (ReabreNoEstorno)
        {
            ExigirDataAtual(novaData, hoje);
            ExigirDataLivre(diaId, novaData);
            dia.VoltarAPrevisto(novaData);
            Status = StatusPlanejamento.Confirmado;
        }
        else
        {
            dia.Dispensar();
        }

        Versao++;
    }

    public bool ReabreNoEstorno => Status is StatusPlanejamento.Confirmado or StatusPlanejamento.Realizado;

    /// <summary>
    /// Muda o que será feito em cada dia que falta. Não exige cobrir os pedidos: o que ficar de fora volta
    /// para a necessidade.
    /// </summary>
    /// <param name="dias">Quantidades por dia. Precisa trazer todos os dias previstos.</param>
    public void Redistribuir(IReadOnlyDictionary<int, IReadOnlyDictionary<int, int>> dias,
        IReadOnlyDictionary<int, ProdutoDoCalculo> produtos, IReadOnlyDictionary<int, int> produzido)
    {
        ExigirEmAberto();

        if (!Previstos.Select(x => x.Id).ToHashSet().SetEquals(dias.Keys))
            throw new RegraNegocioException("Os dias restantes do plano mudaram. Confira a divisão de novo.");

        foreach (var dia in Previstos)
        {
            PesoDoDia.Exigir(dias[dia.Id], produtos, CapacidadeDiaGramas, dia.DataPrevista);
            dia.Redistribuir(dias[dia.Id]);

            foreach (var produto in dias[dia.Id].Keys)
                ObterItem(produtos[produto]);
        }

        AtualizarMetas(produzido);
        Versao++;
    }

    /// <summary>Rolos que faltam para a meta, por produto. Zero para o que já passou dela.</summary>
    public Dictionary<int, int> Restante(IReadOnlyDictionary<int, int> produzido) =>
        _itens.ToDictionary(
            x => x.ProdutoId, x => Math.Max(0, x.QuantidadeMeta - produzido.GetValueOrDefault(x.ProdutoId)));

    /// <summary>Os dias que faltam não fecham a meta, porque se produziu diferente do previsto.</summary>
    public bool PrecisaRedistribuir(IReadOnlyDictionary<int, int> produzido) =>
        Status == StatusPlanejamento.Confirmado
        && Restante(produzido).Any(x => x.Value != QuantidadePrevista(x.Key));

    public IEnumerable<PlanejamentoDia> Previstos => _dias.Where(x => x.Status == StatusPlanejamentoDia.Previsto);

    private int QuantidadePrevista(int produtoId) =>
        Previstos.SelectMany(x => x.Itens).Where(x => x.ProdutoId == produtoId).Sum(x => x.Quantidade);

    private void AtualizarMetas(IReadOnlyDictionary<int, int> produzido) =>
        _itens.ForEach(x => x.DefinirMeta(
            produzido.GetValueOrDefault(x.ProdutoId) + QuantidadePrevista(x.ProdutoId)));

    private PlanejamentoItem ObterItem(ProdutoDoCalculo produto)
    {
        var item = _itens.Find(x => x.ProdutoId == produto.ProdutoId);
        if (item is null)
            _itens.Add(item = new PlanejamentoItem(produto));

        return item;
    }

    private void Validar(
        IReadOnlyCollection<Necessidade> necessidades, IReadOnlyCollection<DiaProposto> dias, DateOnly hoje)
    {
        if (dias.Count == 0)
            throw new RegraNegocioException("Inclua ao menos um dia de produção.");

        if (dias.DistinctBy(x => x.Data).Count() != dias.Count)
            throw new RegraNegocioException("Cada dia de produção precisa de uma data diferente.");

        var produtos = necessidades.ToDictionary(x => x.Produto.ProdutoId, x => x.Produto);

        foreach (var dia in dias)
        {
            ExigirDataAtual(dia.Data, hoje);
            PesoDoDia.Exigir(dia.Quantidades, produtos, CapacidadeDiaGramas, dia.Data);
        }

        if (necessidades.Any(x => dias.Sum(d => (long)d.Quantidades.GetValueOrDefault(x.Produto.ProdutoId)) < x.Obrigatoria))
            throw new RegraNegocioException("O plano não cobre todos os pedidos. Aumente as quantidades ou os dias.");
    }

    private PlanejamentoDia ObterPrevisto(int diaId) =>
        _dias.Find(x => x.Id == diaId && x.Status == StatusPlanejamentoDia.Previsto)
        ?? throw new RegraNegocioException("Este dia não está mais previsto no plano.");

    private void ExigirDataLivre(int diaId, DateOnly data)
    {
        if (Previstos.Any(x => x.Id != diaId && x.DataPrevista == data))
            throw new RegraNegocioException("Este plano já tem produção prevista nessa data.");
    }

    private static void ExigirDataAtual(DateOnly data, DateOnly hoje)
    {
        if (data < hoje)
            throw new RegraNegocioException($"A data {data:dd/MM/yyyy} já passou. Escolha hoje ou uma data futura.");
    }

    private void ExigirEmAberto()
    {
        if (Status != StatusPlanejamento.Confirmado)
            throw new RegraNegocioException("Este plano já foi finalizado e não pode ser alterado.");
    }
}

/// <summary>Total do plano para um produto e a necessidade que o motivou.</summary>
public class PlanejamentoItem
{
    public int Id { get; private set; }
    public int PlanejamentoId { get; private set; }
    public int ProdutoId { get; private set; }
    public int PesoUnitarioGramas { get; private set; }
    public int NecessidadeObrigatoria { get; private set; }
    public int ReposicaoDesejada { get; private set; }
    public int QuantidadeMeta { get; private set; }

    private PlanejamentoItem() { }

    internal PlanejamentoItem(ProdutoDoCalculo produto)
    {
        ProdutoId = produto.ProdutoId;
        PesoUnitarioGramas = produto.PesoGramas;
    }

    internal void Necessidade(Necessidade necessidade)
    {
        NecessidadeObrigatoria = necessidade.Obrigatoria;
        ReposicaoDesejada = necessidade.Reposicao;
    }

    internal void DefinirMeta(int quantidade) => QuantidadeMeta = quantidade;

    internal void ReduzirMeta(int quantidade) => QuantidadeMeta = Math.Max(0, QuantidadeMeta - quantidade);
}

public class PlanejamentoPedido
{
    public int PlanejamentoId { get; private set; }
    public int PedidoId { get; private set; }

    private PlanejamentoPedido() { }

    internal PlanejamentoPedido(int pedidoId) => PedidoId = pedidoId;
}
