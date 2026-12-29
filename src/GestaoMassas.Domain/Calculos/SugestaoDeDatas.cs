namespace GestaoMassas.Domain.Calculos;

public static class SugestaoDeDatas
{
    /// <summary>Próximas datas livres, a partir de hoje, nos dias da semana em que há produção.</summary>
    public static List<DateOnly> Proximas(
        int quantidade, DateOnly hoje, IReadOnlySet<DayOfWeek> diasDeProducao, IReadOnlySet<DateOnly> ocupadas)
    {
        var datas = new List<DateOnly>();

        for (var data = hoje; datas.Count < quantidade && diasDeProducao.Count > 0; data = data.AddDays(1))
            if (diasDeProducao.Contains(data.DayOfWeek) && !ocupadas.Contains(data))
                datas.Add(data);

        return datas;
    }
}
