using GestaoMassas.Application.Produtos;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/produtos")]
public class ProdutosController(ProdutoService service) : ControllerBase
{
    [HttpGet]
    public Task<List<ProdutoResponse>> Listar(CancellationToken cancellationToken) =>
        service.ListarAsync(cancellationToken);

    [HttpGet("{id:int}")]
    public Task<ProdutoResponse> Obter(int id, CancellationToken cancellationToken) =>
        service.ObterAsync(id, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<ProdutoResponse>> Criar(
        SalvarProdutoRequest dados, CancellationToken cancellationToken)
    {
        var produto = await service.CriarAsync(dados, cancellationToken);
        return CreatedAtAction(nameof(Obter), new { id = produto.Id }, produto);
    }

    [HttpPut("{id:int}")]
    public Task<ProdutoResponse> Atualizar(
        int id, AtualizarProdutoRequest dados, CancellationToken cancellationToken) =>
        service.AtualizarAsync(id, dados, cancellationToken);
}
