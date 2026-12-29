using System.Security.Cryptography;
using System.Text.Json;
using GestaoMassas.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Comum;

/// <summary>Operação já concluída, identificada pela chave que a tela gerou.</summary>
public class OperacaoProcessada
{
    public Guid Chave { get; init; }
    public string Operacao { get; init; } = "";

    /// <summary>Resumo dos dados enviados, para reconhecer a mesma chave usada com outros dados.</summary>
    public string HashRequisicao { get; init; } = "";

    /// <summary>Registro que a operação criou.</summary>
    public int RecursoId { get; init; }

    public int UsuarioId { get; init; }
    public DateTime CriadaEm { get; init; }
}

/// <summary>
/// Executa uma operação crítica uma única vez por chave. Tudo ocorre em uma transação, com a trava
/// operacional: se algo falhar, nada fica gravado, nem a chave.
/// </summary>
public class OperacaoUnica(IAppDbContext db)
{
    /// <param name="executar">Realiza a operação e devolve o id do registro criado.</param>
    /// <returns>O id do registro, criado agora ou no primeiro envio.</returns>
    public Task<int> ExecutarAsync<T>(
        string operacao, Guid chave, T dados, int usuarioId, Func<Task<int>> executar,
        CancellationToken cancellationToken) =>
        db.ExecutarComTravaAsync(async () =>
        {
            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(dados)));
            var anterior = await db.OperacoesProcessadas.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Chave == chave, cancellationToken);

            if (anterior is not null)
                return (anterior.Operacao, anterior.HashRequisicao, anterior.UsuarioId) == (operacao, hash, usuarioId)
                    ? anterior.RecursoId
                    : throw new RegraNegocioException(
                        "O envio anterior já foi registrado, com outros dados. Volte à lista e confira antes de lançar de novo.");

            var recursoId = await executar();

            db.OperacoesProcessadas.Add(new OperacaoProcessada
            {
                Chave = chave, Operacao = operacao, HashRequisicao = hash, RecursoId = recursoId,
                UsuarioId = usuarioId, CriadaEm = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);

            return recursoId;
        }, cancellationToken);
}
