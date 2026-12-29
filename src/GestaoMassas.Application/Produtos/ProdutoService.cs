using System.Linq.Expressions;
using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Produtos;

public class ProdutoService(IAppDbContext db)
{
    private static readonly Expression<Func<Produto, ProdutoResponse>> ParaResponse =
        x => new ProdutoResponse(x.Id, x.Nome, x.PesoGramas, x.PrecoVenda, x.EstoqueSeguranca, x.Ativo);

    /// <summary>São poucos produtos, por isso a lista é completa: ativos primeiro, do mais leve ao mais pesado.</summary>
    public Task<List<ProdutoResponse>> ListarAsync(CancellationToken cancellationToken) =>
        db.Produtos.AsNoTracking()
            .OrderByDescending(x => x.Ativo).ThenBy(x => x.PesoGramas).ThenBy(x => x.NomeNormalizado)
            .Select(ParaResponse)
            .ToListAsync(cancellationToken);

    public async Task<ProdutoResponse> ObterAsync(int id, CancellationToken cancellationToken) =>
        await db.Produtos.AsNoTracking().Where(x => x.Id == id).Select(ParaResponse)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw NaoEncontrado();

    public async Task<ProdutoResponse> CriarAsync(SalvarProdutoRequest dados, CancellationToken cancellationToken)
    {
        var produto = new Produto(
            dados.Nome, dados.PesoGramas!.Value, dados.PrecoVenda!.Value, dados.EstoqueSeguranca!.Value);

        db.Produtos.Add(produto);
        await SalvarAsync(produto, cancellationToken);

        return await ObterAsync(produto.Id, cancellationToken);
    }

    /// <remarks>Usa a trava porque o peso e a situação do produto entram no cálculo da produção.</remarks>
    public Task<ProdutoResponse> AtualizarAsync(
        int id, AtualizarProdutoRequest dados, CancellationToken cancellationToken) =>
        db.ExecutarComTravaAsync(() => AlterarAsync(id, dados, cancellationToken), cancellationToken);

    private async Task<ProdutoResponse> AlterarAsync(
        int id, AtualizarProdutoRequest dados, CancellationToken cancellationToken)
    {
        var produto = await db.Produtos.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw NaoEncontrado();

        // Pedidos e estoque viram quilos pelo peso do produto, por isso ele não muda depois do primeiro uso.
        if (dados.PesoGramas != produto.PesoGramas
            && (await db.Pedidos.AnyAsync(x => x.Itens.Any(i => i.ProdutoId == id), cancellationToken)
                || await db.EstoqueMovimentacoes.AnyAsync(x => x.ProdutoId == id, cancellationToken)
                || await db.Planejamentos.AnyAsync(x => x.Itens.Any(i => i.ProdutoId == id), cancellationToken)))
            throw new RegraNegocioException(
                "O peso não pode mudar, porque este produto já foi usado em pedidos, no estoque ou em um plano. Cadastre outro produto.");

        produto.Alterar(dados.Nome, dados.PesoGramas!.Value, dados.PrecoVenda!.Value,
            dados.EstoqueSeguranca!.Value, dados.Ativo!.Value);
        await SalvarAsync(produto, cancellationToken);

        return await ObterAsync(id, cancellationToken);
    }

    /// <remarks>
    /// A consulta permite uma mensagem clara. Em gravações simultâneas, quem garante é o índice único do banco.
    /// </remarks>
    private async Task SalvarAsync(Produto produto, CancellationToken cancellationToken)
    {
        if (await db.Produtos.AnyAsync(
                x => x.Id != produto.Id && x.NomeNormalizado == produto.NomeNormalizado, cancellationToken))
            throw new RegraNegocioException("Já existe um produto com esse nome.");

        await db.SaveChangesAsync(cancellationToken);
    }

    private static RegistroNaoEncontradoException NaoEncontrado() => new("Produto não encontrado.");
}
