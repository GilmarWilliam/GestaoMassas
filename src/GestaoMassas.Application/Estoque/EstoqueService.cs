using System.Linq.Expressions;
using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Estoque;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Estoque;

public class EstoqueService(IAppDbContext db, OperacaoUnica operacaoUnica)
{
    internal static readonly Expression<Func<EstoqueMovimentacao, MovimentacaoResponse>> ParaResponse =
        x => new MovimentacaoResponse(
            x.Id, x.ProdutoId, x.Produto.Nome, x.DataHora, x.Tipo, x.Origem, x.Quantidade, x.SaldoApos, x.Motivo);

    /// <summary>Produtos ativos, e também os inativos que ainda têm rolos em estoque.</summary>
    public Task<List<SaldoResponse>> ListarSaldosAsync(CancellationToken cancellationToken) =>
        db.Produtos.AsNoTracking()
            .Select(x => new
            {
                Produto = x,
                // O registro de saldo só existe a partir da primeira movimentação.
                Quantidade = db.EstoqueSaldos.Where(s => s.ProdutoId == x.Id).Sum(s => s.Quantidade)
            })
            .Where(x => x.Produto.Ativo || x.Quantidade > 0)
            .OrderByDescending(x => x.Produto.Ativo)
            .ThenBy(x => x.Produto.PesoGramas).ThenBy(x => x.Produto.NomeNormalizado)
            .Select(x => new SaldoResponse(
                x.Produto.Id, x.Produto.Nome, x.Produto.PesoGramas, x.Produto.Ativo, x.Produto.EstoqueSeguranca,
                x.Quantidade, db.EstoqueMovimentacoes.Any(m => m.ProdutoId == x.Produto.Id)))
            .ToListAsync(cancellationToken);

    /// <summary>Da mais recente para a mais antiga.</summary>
    public Task<ResultadoPaginado<MovimentacaoResponse>> ListarMovimentacoesAsync(
        FiltroMovimentacoes filtro, CancellationToken cancellationToken) =>
        db.EstoqueMovimentacoes.AsNoTracking()
            .Where(x => filtro.ProdutoId == null || x.ProdutoId == filtro.ProdutoId)
            .OrderByDescending(x => x.Id)
            .Select(ParaResponse)
            .PaginarAsync(filtro, cancellationToken);

    public async Task<MovimentacaoResponse> LancarAsync(
        LancamentoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        var id = await operacaoUnica.ExecutarAsync("LancamentoDeEstoque", dados.Chave!.Value, dados, usuarioId,
            () => RegistrarAsync(dados, usuarioId, cancellationToken), cancellationToken);

        return await db.EstoqueMovimentacoes.AsNoTracking()
            .Where(x => x.Id == id).Select(ParaResponse).SingleAsync(cancellationToken);
    }

    private async Task<int> RegistrarAsync(
        LancamentoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        var saldo = await ObterSaldoAsync(dados.ProdutoId!.Value, cancellationToken);
        var quantidade = dados.Quantidade!.Value;

        if (dados.Tipo == TipoLancamento.EstoqueInicial
            && await db.EstoqueMovimentacoes.AnyAsync(x => x.ProdutoId == saldo.ProdutoId, cancellationToken))
            throw new RegraNegocioException(
                "Este produto já tem movimentações. Para corrigir a quantidade, use a contagem.");

        if (dados.Tipo == TipoLancamento.Contagem && dados.SaldoConferido != saldo.Quantidade)
            throw new RegraNegocioException(
                $"O estoque mudou enquanto você contava. Saldo atual: {saldo.Quantidade}. Confira a contagem.");

        var movimentacao = dados.Tipo switch
        {
            TipoLancamento.Contagem => saldo.CorrigirPelaContagem(quantidade, dados.Motivo, usuarioId),
            TipoLancamento.EstoqueInicial => Movimentar(OrigemMovimentacao.EstoqueInicial),
            TipoLancamento.AjustePositivo => Movimentar(OrigemMovimentacao.AjustePositivo),
            TipoLancamento.AjusteNegativo => Movimentar(OrigemMovimentacao.AjusteNegativo),
            TipoLancamento.Perda => Movimentar(OrigemMovimentacao.Perda),
            _ => throw new InvalidOperationException($"Tipo de lançamento sem tratamento: {dados.Tipo}.")
        };

        db.EstoqueMovimentacoes.Add(movimentacao);
        await db.SaveChangesAsync(cancellationToken);
        return movimentacao.Id;

        EstoqueMovimentacao Movimentar(OrigemMovimentacao origem) =>
            saldo.Movimentar(origem, quantidade, dados.Motivo, usuarioId);
    }

    /// <summary>Movimentação causada por outra operação, que já detém a trava e grava tudo ao final.</summary>
    internal async Task MovimentarAsync(int produtoId, OrigemMovimentacao origem, int quantidade, string motivo,
        int usuarioId, int? producaoId, int? entregaId, CancellationToken cancellationToken)
    {
        var saldo = await ObterSaldoAsync(produtoId, cancellationToken);
        db.EstoqueMovimentacoes.Add(saldo.Movimentar(origem, quantidade, motivo, usuarioId, producaoId, entregaId));
    }

    private async Task<EstoqueSaldo> ObterSaldoAsync(int produtoId, CancellationToken cancellationToken)
    {
        if (await db.EstoqueSaldos.SingleOrDefaultAsync(x => x.ProdutoId == produtoId, cancellationToken) is { } saldo)
            return saldo;

        if (!await db.Produtos.AnyAsync(x => x.Id == produtoId, cancellationToken))
            throw new RegistroNaoEncontradoException("Produto não encontrado.");

        return db.EstoqueSaldos.Add(new EstoqueSaldo(produtoId)).Entity;
    }
}
