using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Comum;

namespace GestaoMassas.Domain.Pedidos;

public class Pedido
{
    public const int TamanhoObservacoes = 1000;
    public const int TamanhoComprador = 150;

    private readonly List<PedidoItem> _itens = [];

    public int Id { get; private set; }
    public TipoPedido Tipo { get; private set; }

    /// <summary>Obrigatório na encomenda e vazio na venda de balcão.</summary>
    public int? ClienteId { get; private set; }

    public Cliente? Cliente { get; private set; }

    /// <summary>Nome informado na venda de balcão, sem cadastro.</summary>
    public string? IdentificacaoComprador { get; private set; }

    public DateOnly DataPedido { get; private set; }
    public DateOnly DataEntregaPrevista { get; private set; }
    public StatusPedido Status { get; private set; }
    public string? Observacoes { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public int CriadoPorId { get; private set; }

    /// <summary>Muda a cada alteração, inclusive dos itens, para detectar edições simultâneas.</summary>
    public int Versao { get; private set; }

    public IReadOnlyCollection<PedidoItem> Itens => _itens;

    private Pedido() { }

    public Pedido(int clienteId, DateOnly dataPedido, DateOnly dataEntregaPrevista, string? observacoes,
        IReadOnlyCollection<ItemSolicitado> itens, int criadoPorId)
    {
        CriadoEm = DateTime.UtcNow;
        CriadoPorId = criadoPorId;
        Alterar(clienteId, dataPedido, dataEntregaPrevista, observacoes, itens);
    }

    /// <summary>Venda feita na hora. A entrega, registrada na mesma operação, a deixa como Entregue.</summary>
    public static Pedido DeBalcao(
        string? comprador, DateOnly data, IReadOnlyCollection<ItemSolicitado> itens, int criadoPorId)
    {
        var pedido = new Pedido
        {
            Tipo = TipoPedido.Balcao,
            IdentificacaoComprador = string.IsNullOrWhiteSpace(comprador) ? null : comprador.Trim(),
            DataPedido = data,
            DataEntregaPrevista = data,
            Status = StatusPedido.Confirmado,
            CriadoEm = DateTime.UtcNow,
            CriadoPorId = criadoPorId
        };

        pedido.DefinirItens(itens);
        return pedido;
    }

    public void Alterar(int clienteId, DateOnly dataPedido, DateOnly dataEntregaPrevista, string? observacoes,
        IReadOnlyCollection<ItemSolicitado> itens)
    {
        ExigirEmAberto();

        if (dataEntregaPrevista < dataPedido)
            throw new RegraNegocioException("A data de entrega não pode ser anterior à data do pedido.");

        DefinirItens(itens);

        ClienteId = clienteId;
        DataPedido = dataPedido;
        DataEntregaPrevista = dataEntregaPrevista;
        Observacoes = string.IsNullOrWhiteSpace(observacoes) ? null : observacoes.Trim();

        ConcluirSemSaldo();
        Versao++;
    }

    private void DefinirItens(IReadOnlyCollection<ItemSolicitado> itens)
    {
        if (itens.Count == 0)
            throw new RegraNegocioException("Inclua ao menos um produto no pedido.");

        if (itens.DistinctBy(x => x.ProdutoId).Count() != itens.Count)
            throw new RegraNegocioException("O mesmo produto não pode aparecer duas vezes no pedido.");

        var removidos = _itens.FindAll(atual => itens.All(x => x.ProdutoId != atual.ProdutoId));

        if (removidos.Exists(x => x.QuantidadeEntregue + x.QuantidadeCancelada > 0))
            throw new RegraNegocioException("Um produto que já teve entrega não pode sair do pedido.");

        removidos.ForEach(x => _itens.Remove(x));
        var precoTravado = TemEntrega;

        foreach (var item in itens)
        {
            if (_itens.Find(x => x.ProdutoId == item.ProdutoId) is { } atual)
                atual.Alterar(item, precoTravado);
            else
                _itens.Add(new PedidoItem(item));
        }
    }

    /// <summary>Existe ao menos uma entrega que não foi estornada.</summary>
    public bool TemEntrega => _itens.Exists(x => x.QuantidadeEntregue > 0);

    /// <summary>Baixa o saldo. Só a entrega chama, para que as duas nunca divirjam.</summary>
    internal void Entregar(IReadOnlyDictionary<int, int> quantidades)
    {
        ExigirConfirmado("receber entregas");

        if (quantidades.Count == 0)
            throw new RegraNegocioException("Informe a quantidade entregue de ao menos um produto.");

        foreach (var (produto, quantidade) in quantidades)
            ObterItem(produto).Entregar(quantidade);

        ConcluirSemSaldo();
        Versao++;
    }

    /// <summary>
    /// Devolve as quantidades ao saldo. O que o cliente já tinha desistido de receber continua cancelado.
    /// Na venda de balcão não há o que entregar depois, então ela é cancelada.
    /// </summary>
    internal void EstornarEntrega(IReadOnlyDictionary<int, int> quantidades)
    {
        foreach (var (produto, quantidade) in quantidades)
            ObterItem(produto).EstornarEntrega(quantidade);

        Status = StatusPedido.Confirmado;

        if (Tipo == TipoPedido.Balcao)
            Cancelar();
        else
            Versao++;
    }

    /// <summary>O cliente desistiu do que falta entregar.</summary>
    public void EncerrarSaldo()
    {
        ExigirConfirmado("ser encerrados");

        if (!TemEntrega)
            throw new RegraNegocioException("Este pedido ainda não teve entrega. Se o cliente desistiu, cancele o pedido.");

        _itens.ForEach(x => x.CancelarSaldo());
        ConcluirSemSaldo();
        Versao++;
    }

    /// <summary>Entregue só quando tudo foi entregue: o que foi cancelado não conta como entregue.</summary>
    private void ConcluirSemSaldo()
    {
        if (TemEntrega && _itens.TrueForAll(x => x.Saldo == 0))
            Status = _itens.Exists(x => x.QuantidadeCancelada > 0) ? StatusPedido.Encerrado : StatusPedido.Entregue;
    }

    private PedidoItem ObterItem(int produtoId) =>
        _itens.Find(x => x.ProdutoId == produtoId)
        ?? throw new RegraNegocioException("Há um produto que não faz parte do pedido.");

    public void Confirmar()
    {
        if (Status != StatusPedido.Pendente)
            throw new RegraNegocioException("Somente pedidos pendentes podem ser confirmados.");

        Status = StatusPedido.Confirmado;
        Versao++;
    }

    public void MarcarPronto()
    {
        if (Status is not (StatusPedido.Confirmado or StatusPedido.EmProducao))
            throw new RegraNegocioException("Somente pedidos confirmados podem ser marcados como prontos.");

        Status = StatusPedido.Pronto;
        Versao++;
    }

    /// <summary>Um plano confirmado passou a atender o pedido.</summary>
    public void EntrarEmProducao() => Mudar(StatusPedido.Confirmado, StatusPedido.EmProducao);

    /// <summary>Nenhum plano em aberto atende mais o pedido.</summary>
    public void SairDaProducao() => Mudar(StatusPedido.EmProducao, StatusPedido.Confirmado);

    private void Mudar(StatusPedido de, StatusPedido para)
    {
        if (Status != de)
            return;

        Status = para;
        Versao++;
    }

    public void Cancelar()
    {
        ExigirEmAberto();

        if (TemEntrega)
            throw new RegraNegocioException(
                "Este pedido já teve entrega. Encerre o saldo ou estorne a entrega antes de cancelar.");

        _itens.ForEach(x => x.CancelarSaldo());
        Status = StatusPedido.Cancelado;
        Versao++;
    }

    private void ExigirEmAberto()
    {
        if (Status == StatusPedido.Cancelado)
            throw new RegraNegocioException("Este pedido está cancelado e não pode ser alterado.");

        if (Status is StatusPedido.Entregue or StatusPedido.Encerrado)
            throw new RegraNegocioException("Este pedido já foi concluído e não pode ser alterado.");
    }

    private void ExigirConfirmado(string acao)
    {
        ExigirEmAberto();

        if (Status == StatusPedido.Pendente)
            throw new RegraNegocioException($"Somente pedidos confirmados podem {acao}.");
    }
}
