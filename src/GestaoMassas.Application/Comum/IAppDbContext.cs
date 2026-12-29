using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Entregas;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Comum;

/// <summary>Acesso ao banco para os casos de uso, sem depender da Infrastructure.</summary>
public interface IAppDbContext
{
    DbSet<Cliente> Clientes { get; }
    DbSet<Produto> Produtos { get; }
    DbSet<Pedido> Pedidos { get; }
    DbSet<EstoqueSaldo> EstoqueSaldos { get; }
    DbSet<EstoqueMovimentacao> EstoqueMovimentacoes { get; }
    DbSet<Planejamento> Planejamentos { get; }
    DbSet<Producao> Producoes { get; }
    DbSet<Entrega> Entregas { get; }
    DbSet<Configuracao> Configuracoes { get; }
    DbSet<OperacaoProcessada> OperacoesProcessadas { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Executa em uma transação, uma operação crítica de cada vez em todo o sistema.
    /// A trava é liberada quando a transação termina.
    /// </summary>
    Task<T> ExecutarComTravaAsync<T>(Func<Task<T>> operacao, CancellationToken cancellationToken);
}
