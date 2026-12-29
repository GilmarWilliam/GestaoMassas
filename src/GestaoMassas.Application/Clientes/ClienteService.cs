using System.Linq.Expressions;
using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Clientes;

public class ClienteService(IAppDbContext db)
{
    private static readonly Expression<Func<Cliente, ClienteResponse>> ParaResponse =
        x => new ClienteResponse(x.Id, x.Nome, x.Telefone, x.Endereco, x.Observacoes, x.Ativo);

    public Task<ResultadoPaginado<ClienteResponse>> ListarAsync(
        FiltroClientes filtro, CancellationToken cancellationToken)
    {
        var consulta = db.Clientes.AsNoTracking();

        if (filtro.Ativo is { } ativo)
            consulta = consulta.Where(x => x.Ativo == ativo);

        if (!string.IsNullOrWhiteSpace(filtro.Pesquisa))
        {
            var termo = TextoDeBusca.PrepararTermo(filtro.Pesquisa);
            consulta = consulta.Where(x => x.TextoBusca.Contains(termo));
        }

        return consulta
            .OrderBy(x => x.TextoBusca).ThenBy(x => x.Id)
            .Select(ParaResponse)
            .PaginarAsync(filtro, cancellationToken);
    }

    public async Task<ClienteResponse> ObterAsync(int id, CancellationToken cancellationToken) =>
        await db.Clientes.AsNoTracking().Where(x => x.Id == id).Select(ParaResponse)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw NaoEncontrado();

    public async Task<ClienteResponse> CriarAsync(SalvarClienteRequest dados, CancellationToken cancellationToken)
    {
        var cliente = new Cliente(dados.Nome, dados.Telefone, dados.Endereco, dados.Observacoes);

        db.Clientes.Add(cliente);
        await db.SaveChangesAsync(cancellationToken);

        return await ObterAsync(cliente.Id, cancellationToken);
    }

    public async Task<ClienteResponse> AtualizarAsync(
        int id, AtualizarClienteRequest dados, CancellationToken cancellationToken)
    {
        var cliente = await db.Clientes.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw NaoEncontrado();

        cliente.Alterar(dados.Nome, dados.Telefone, dados.Endereco, dados.Observacoes, dados.Ativo!.Value);
        await db.SaveChangesAsync(cancellationToken);

        return await ObterAsync(id, cancellationToken);
    }

    private static RegistroNaoEncontradoException NaoEncontrado() => new("Cliente não encontrado.");
}
