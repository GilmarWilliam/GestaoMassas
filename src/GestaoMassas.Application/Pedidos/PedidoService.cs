using System.Linq.Expressions;
using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Pedidos;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Pedidos;

public class PedidoService(IAppDbContext db, OperacaoUnica operacaoUnica)
{
    internal const string SemNome = "Venda de balcão";

    internal static readonly Expression<Func<Pedido, PedidoResponse>> ParaResponse =
        x => new PedidoResponse(
            x.Id, x.Tipo, x.ClienteId,
            x.Cliente != null ? x.Cliente.Nome : x.IdentificacaoComprador ?? SemNome,
            x.DataPedido, x.DataEntregaPrevista, x.Status, x.Observacoes, x.Versao,
            x.Itens
                .OrderBy(i => i.Produto.PesoGramas).ThenBy(i => i.ProdutoId)
                .Select(i => new ItemPedidoResponse(
                    i.ProdutoId, i.Produto.Nome, i.QuantidadeSolicitada, i.PrecoUnitario, i.QuantidadeEntregue,
                    i.QuantidadeCancelada))
                .ToList());

    public Task<ResultadoPaginado<PedidoResponse>> ListarAsync(
        FiltroPedidos filtro, CancellationToken cancellationToken)
    {
        var consulta = Filtrar(db.Pedidos.AsNoTracking(), filtro.Cliente, filtro.Status);

        if (filtro.EntregaDe is { } de)
            consulta = consulta.Where(x => x.DataEntregaPrevista >= de);

        if (filtro.EntregaAte is { } ate)
            consulta = consulta.Where(x => x.DataEntregaPrevista <= ate);

        // Em aberto, interessa o que vence antes. Entre os concluídos, o que aconteceu por último.
        var soConcluidos = filtro.Status is { Length: > 0 } filtrados && filtrados.All(x =>
            x is StatusPedido.Entregue or StatusPedido.Encerrado or StatusPedido.Cancelado);

        return (soConcluidos
                ? consulta.OrderByDescending(x => x.DataEntregaPrevista).ThenByDescending(x => x.Id)
                : consulta.OrderBy(x => x.DataEntregaPrevista).ThenBy(x => x.DataPedido).ThenBy(x => x.Id))
            .Select(ParaResponse)
            .PaginarAsync(filtro, cancellationToken);
    }

    /// <param name="cliente">Parte do nome ou do telefone do cliente, ou do nome de quem comprou no balcão.</param>
    /// <param name="status">Vazio traz todos.</param>
    internal static IQueryable<Pedido> Filtrar(IQueryable<Pedido> consulta, string? cliente, StatusPedido[]? status)
    {
        if (!string.IsNullOrWhiteSpace(cliente))
        {
            var termo = TextoDeBusca.PrepararTermo(cliente);
            var comprador = cliente.Trim().ToLowerInvariant();
            consulta = consulta.Where(x => x.Cliente!.TextoBusca.Contains(termo)
                || x.IdentificacaoComprador!.ToLower().Contains(comprador));
        }

        return status is { Length: > 0 } ? consulta.Where(x => status.Contains(x.Status)) : consulta;
    }

    public async Task<PedidoResponse> ObterAsync(int id, CancellationToken cancellationToken) =>
        await db.Pedidos.AsNoTracking().Where(x => x.Id == id).Select(ParaResponse)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw NaoEncontrado();

    /// <summary>Todo pedido nasce pendente. Confirmar é uma decisão separada.</summary>
    public async Task<PedidoResponse> CriarAsync(
        CriarPedidoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        var id = await operacaoUnica.ExecutarAsync("CriacaoDePedido", dados.Chave!.Value, dados, usuarioId,
            () => RegistrarAsync(dados, usuarioId, cancellationToken), cancellationToken);

        return await ObterAsync(id, cancellationToken);
    }

    private async Task<int> RegistrarAsync(
        CriarPedidoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        await ExigirCadastrosAtivosAsync(dados, atual: null, cancellationToken);

        var pedido = new Pedido(dados.ClienteId!.Value, dados.DataPedido!.Value, dados.DataEntregaPrevista!.Value,
            dados.Observacoes, ParaItens(dados.Itens), usuarioId);

        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync(cancellationToken);

        return pedido.Id;
    }

    public Task<PedidoResponse> AtualizarAsync(
        int id, AtualizarPedidoRequest dados, CancellationToken cancellationToken) =>
        MudarAsync(id, dados.Versao!.Value, async pedido =>
        {
            await ExigirCadastrosAtivosAsync(dados, pedido, cancellationToken);
            await ExigirHistoricoPreservadoAsync(dados, pedido, cancellationToken);

            pedido.Alterar(dados.ClienteId!.Value, dados.DataPedido!.Value, dados.DataEntregaPrevista!.Value,
                dados.Observacoes, ParaItens(dados.Itens));
        }, cancellationToken);

    public Task<PedidoResponse> ConfirmarAsync(int id, int versao, CancellationToken cancellationToken) =>
        MudarAsync(id, versao, pedido =>
        {
            pedido.Confirmar();
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<PedidoResponse> MarcarProntoAsync(int id, int versao, CancellationToken cancellationToken) =>
        MudarAsync(id, versao, pedido =>
        {
            pedido.MarcarPronto();
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<PedidoResponse> CancelarAsync(int id, int versao, CancellationToken cancellationToken) =>
        MudarAsync(id, versao, pedido =>
        {
            pedido.Cancelar();
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<PedidoResponse> EncerrarSaldoAsync(int id, int versao, CancellationToken cancellationToken) =>
        MudarAsync(id, versao, pedido =>
        {
            pedido.EncerrarSaldo();
            return Task.CompletedTask;
        }, cancellationToken);

    /// <remarks>Usa a trava porque os pedidos confirmados entram no cálculo da produção.</remarks>
    private Task<PedidoResponse> MudarAsync(
        int id, int versao, Func<Pedido, Task> mudar, CancellationToken cancellationToken) =>
        db.ExecutarComTravaAsync(async () =>
        {
            var pedido = await CarregarAsync(id, versao, cancellationToken);
            await mudar(pedido);
            await db.SaveChangesAsync(cancellationToken);
            return await ObterAsync(id, cancellationToken);
        }, cancellationToken);

    internal async Task<Pedido> CarregarAsync(int id, int versao, CancellationToken cancellationToken)
    {
        var pedido = await db.Pedidos.Include(x => x.Itens)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw NaoEncontrado();

        return pedido.Versao == versao ? pedido : throw new RegistroAlteradoException();
    }

    /// <summary>Mesmo estornada, a entrega continua no histórico e precisa do item do pedido.</summary>
    private async Task ExigirHistoricoPreservadoAsync(
        SalvarPedidoRequest dados, Pedido pedido, CancellationToken cancellationToken)
    {
        var mantidos = dados.Itens.Select(x => x.ProdutoId!.Value).ToList();

        if (await db.Entregas.Where(x => x.PedidoId == pedido.Id).SelectMany(x => x.Itens)
                .AnyAsync(x => !mantidos.Contains(x.PedidoItem.ProdutoId), cancellationToken))
            throw new RegraNegocioException("Um produto que já teve entrega não pode sair do pedido.");
    }

    /// <summary>Inativos não entram em pedidos novos, mas os que já estão no pedido continuam valendo.</summary>
    private async Task ExigirCadastrosAtivosAsync(
        SalvarPedidoRequest dados, Pedido? atual, CancellationToken cancellationToken)
    {
        if (dados.ClienteId != atual?.ClienteId
            && !await db.Clientes.AnyAsync(x => x.Id == dados.ClienteId && x.Ativo, cancellationToken))
            throw new RegraNegocioException("Escolha um cliente ativo.");

        var novos = dados.Itens.Select(x => x.ProdutoId!.Value)
            .Except(atual?.Itens.Select(x => x.ProdutoId) ?? [])
            .ToList();
        await ExigirProdutosAtivosAsync(novos, cancellationToken);
    }

    internal async Task ExigirProdutosAtivosAsync(List<int> novos, CancellationToken cancellationToken)
    {
        if (await db.Produtos.CountAsync(x => novos.Contains(x.Id) && x.Ativo, cancellationToken) != novos.Count)
            throw new RegraNegocioException("Escolha somente produtos ativos.");
    }

    internal static List<ItemSolicitado> ParaItens(IEnumerable<ItemPedidoRequest> itens) =>
        itens
            .Select(x => new ItemSolicitado(x.ProdutoId!.Value, x.Quantidade!.Value, x.PrecoUnitario!.Value))
            .ToList();

    private static RegistroNaoEncontradoException NaoEncontrado() => new("Pedido não encontrado.");
}
