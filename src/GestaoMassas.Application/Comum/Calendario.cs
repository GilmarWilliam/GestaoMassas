namespace GestaoMassas.Application.Comum;

/// <summary>A data de hoje no Brasil, qualquer que seja o fuso do servidor.</summary>
public class Calendario
{
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <remarks>Virtual para que os testes possam avançar os dias.</remarks>
    public virtual DateOnly Hoje => DateOnly.FromDateTime(NoBrasil(DateTime.UtcNow));

    /// <summary>Momento em que a data começa no Brasil, em UTC, como o banco grava.</summary>
    public static DateTime InicioDoDia(DateOnly data) =>
        TimeZoneInfo.ConvertTimeToUtc(data.ToDateTime(TimeOnly.MinValue), Fuso);

    public static DateTime NoBrasil(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Fuso);
}
