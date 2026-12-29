using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Entregas;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Infrastructure.Persistencia;

/// <remarks>
/// As tabelas de perfis (roles) já são criadas, mas não usadas: permitem incluir
/// permissões diferentes no futuro sem alterar as tabelas de usuários.
/// </remarks>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<Usuario, IdentityRole<int>, int>(options), IDataProtectionKeyContext, IAppDbContext
{
    /// <summary>Número arbitrário e fixo que identifica a trava operacional no PostgreSQL.</summary>
    private const long TravaOperacional = 640_001;

    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<EstoqueSaldo> EstoqueSaldos => Set<EstoqueSaldo>();
    public DbSet<EstoqueMovimentacao> EstoqueMovimentacoes => Set<EstoqueMovimentacao>();
    public DbSet<Planejamento> Planejamentos => Set<Planejamento>();
    public DbSet<Producao> Producoes => Set<Producao>();
    public DbSet<Entrega> Entregas => Set<Entrega>();
    public DbSet<Configuracao> Configuracoes => Set<Configuracao>();
    public DbSet<OperacaoProcessada> OperacoesProcessadas => Set<OperacaoProcessada>();

    /// <summary>Chaves que protegem o cookie. No banco, sobrevivem a reinícios e novas versões.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public async Task<T> ExecutarComTravaAsync<T>(Func<Task<T>> operacao, CancellationToken cancellationToken)
    {
        await using var transacao = await Database.BeginTransactionAsync(cancellationToken);
        await Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({TravaOperacional})", cancellationToken);

        var resultado = await operacao();

        await transacao.CommitAsync(cancellationToken);
        return resultado;
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
