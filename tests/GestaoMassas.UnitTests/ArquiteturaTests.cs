using System.Reflection;
using GestaoMassas.Domain.Comum;

namespace GestaoMassas.UnitTests;

/// <summary>Garante que as camadas internas continuem independentes de banco e HTTP.</summary>
public class ArquiteturaTests
{
    private static readonly string[] Tecnologias =
        ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql"];

    [Fact]
    public void Domain_NaoDependeDeOutrasCamadasNemDeTecnologia() =>
        Assert.Empty(ReferenciasProibidas(
            typeof(RegraNegocioException).Assembly, ["GestaoMassas.", .. Tecnologias]));

    [Fact]
    public void Application_NaoDependeDaInfraestruturaNemDaApi() =>
        Assert.Empty(ReferenciasProibidas(
            typeof(Application.DependencyInjection).Assembly,
            ["GestaoMassas.Infrastructure", "GestaoMassas.Api", "Microsoft.AspNetCore", "Npgsql"]));

    private static IEnumerable<string> ReferenciasProibidas(Assembly assembly, string[] prefixos) =>
        assembly.GetReferencedAssemblies()
            .Select(x => x.Name!)
            .Where(nome => prefixos.Any(p => nome.StartsWith(p, StringComparison.Ordinal)));
}
