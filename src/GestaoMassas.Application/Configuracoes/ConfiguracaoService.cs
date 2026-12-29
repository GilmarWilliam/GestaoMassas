using System.ComponentModel.DataAnnotations;
using GestaoMassas.Application.Comum;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Configuracoes;

public record ConfiguracaoRequest
{
    [Required(ErrorMessage = "Informe quanto é produzido por dia.")]
    public int? CapacidadeDiaGramas { get; init; }

    [Required(ErrorMessage = "Marque ao menos um dia da semana.")]
    public List<DayOfWeek> DiasDeProducao { get; init; } = [];
}

public record ConfiguracaoResponse(int CapacidadeDiaGramas, IReadOnlyList<DayOfWeek> DiasDeProducao);

public class ConfiguracaoService(IAppDbContext db)
{
    public async Task<ConfiguracaoResponse> ObterAsync(CancellationToken cancellationToken)
    {
        var atual = await db.Configuracoes.AsNoTracking().SingleAsync(cancellationToken);
        return new ConfiguracaoResponse(atual.CapacidadeDiaGramas, atual.DiasDeProducao.Order().ToList());
    }

    public async Task<ConfiguracaoResponse> AtualizarAsync(
        ConfiguracaoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        var configuracao = await db.Configuracoes.SingleAsync(cancellationToken);
        configuracao.Alterar(dados.CapacidadeDiaGramas!.Value, dados.DiasDeProducao, usuarioId);

        await db.SaveChangesAsync(cancellationToken);
        return await ObterAsync(cancellationToken);
    }
}
