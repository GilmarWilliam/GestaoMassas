using GestaoMassas.Application.Comum;

namespace GestaoMassas.IntegrationTests.Infra;

/// <summary>Permite simular a virada do dia. Sem data definida, usa a de verdade.</summary>
public class CalendarioDeTeste : Calendario
{
    public DateOnly? Data { get; set; }

    public override DateOnly Hoje => Data ?? base.Hoje;
}
