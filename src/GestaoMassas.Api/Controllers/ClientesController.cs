using GestaoMassas.Application.Clientes;
using GestaoMassas.Application.Comum;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/clientes")]
public class ClientesController(ClienteService service) : ControllerBase
{
    [HttpGet]
    public Task<ResultadoPaginado<ClienteResponse>> Listar(
        [FromQuery] FiltroClientes filtro, CancellationToken cancellationToken) =>
        service.ListarAsync(filtro, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<ClienteResponse> Obter(int id, CancellationToken cancellationToken) =>
        service.ObterAsync(id, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<ClienteResponse>> Criar(
        SalvarClienteRequest dados, CancellationToken cancellationToken)
    {
        var cliente = await service.CriarAsync(dados, cancellationToken);
        return CreatedAtAction(nameof(Obter), new { id = cliente.Id }, cliente);
    }

    [HttpPut("{id:int}")]
    public Task<ClienteResponse> Atualizar(
        int id, AtualizarClienteRequest dados, CancellationToken cancellationToken) =>
        service.AtualizarAsync(id, dados, cancellationToken);
}
