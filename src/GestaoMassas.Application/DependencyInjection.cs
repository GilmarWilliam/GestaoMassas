using GestaoMassas.Application.Clientes;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Configuracoes;
using GestaoMassas.Application.Dashboard;
using GestaoMassas.Application.Entregas;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Application.Producoes;
using GestaoMassas.Application.Produtos;
using GestaoMassas.Application.Relatorios;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoMassas.Application;

public static class DependencyInjection
{
    /// <summary>Registra os casos de uso. Cada módulo do MVP será incluído aqui.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services
            .AddScoped<ClienteService>()
            .AddScoped<ProdutoService>()
            .AddScoped<PedidoService>()
            .AddScoped<EntregaService>()
            .AddScoped<EstoqueService>()
            .AddScoped<PlanejamentoService>()
            .AddScoped<ConsultaDePlanejamentos>()
            .AddScoped<ProducaoService>()
            .AddScoped<ConsultaDeProducoes>()
            .AddScoped<ConfiguracaoService>()
            .AddScoped<DashboardService>()
            .AddScoped<RelatorioService>()
            .AddScoped<OperacaoUnica>()
            .AddSingleton<Calendario>();
}
