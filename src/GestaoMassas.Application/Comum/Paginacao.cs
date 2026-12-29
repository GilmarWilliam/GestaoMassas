using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Comum;

public record FiltroPaginado
{
    [Range(1, 1_000_000, ErrorMessage = "A página deve ser maior que zero.")]
    public int Pagina { get; init; } = 1;

    [Range(1, 100, ErrorMessage = "O tamanho da página deve estar entre 1 e 100.")]
    public int TamanhoPagina { get; init; } = 20;
}

public record ResultadoPaginado<T>(IReadOnlyList<T> Itens, int Total, int Pagina, int TamanhoPagina);

public static class PaginacaoExtensions
{
    /// <summary>A consulta deve vir ordenada por um critério sem empates.</summary>
    public static async Task<ResultadoPaginado<T>> PaginarAsync<T>(
        this IQueryable<T> consulta, FiltroPaginado filtro, CancellationToken cancellationToken)
    {
        var total = await consulta.CountAsync(cancellationToken);
        var itens = await consulta
            .Skip((filtro.Pagina - 1) * filtro.TamanhoPagina)
            .Take(filtro.TamanhoPagina)
            .ToListAsync(cancellationToken);

        return new ResultadoPaginado<T>(itens, total, filtro.Pagina, filtro.TamanhoPagina);
    }
}
