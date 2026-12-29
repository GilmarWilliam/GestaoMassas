using GestaoMassas.Domain.Comum;

namespace GestaoMassas.Domain.Cadastros;

/// <summary>Linha única. Mudar a configuração não altera planos nem produções já registrados.</summary>
public class Configuracao
{
    public const int IdUnico = 1;

    // Limite técnico, contra erro de digitação.
    public const int CapacidadeMaximaGramas = 10_000_000;

    public int Id { get; private set; } = IdUnico;
    public int CapacidadeDiaGramas { get; private set; }

    public bool ProduzDomingo { get; private set; }
    public bool ProduzSegunda { get; private set; }
    public bool ProduzTerca { get; private set; }
    public bool ProduzQuarta { get; private set; }
    public bool ProduzQuinta { get; private set; }
    public bool ProduzSexta { get; private set; }
    public bool ProduzSabado { get; private set; }

    public DateTime? AlteradoEm { get; private set; }
    public int? AlteradoPorId { get; private set; }

    private Configuracao() { }

    /// <summary>Dias da semana usados para sugerir datas. Não impedem produzir em outro dia.</summary>
    public IReadOnlySet<DayOfWeek> DiasDeProducao =>
        new (DayOfWeek Dia, bool Produz)[]
        {
            (DayOfWeek.Sunday, ProduzDomingo), (DayOfWeek.Monday, ProduzSegunda),
            (DayOfWeek.Tuesday, ProduzTerca), (DayOfWeek.Wednesday, ProduzQuarta),
            (DayOfWeek.Thursday, ProduzQuinta), (DayOfWeek.Friday, ProduzSexta), (DayOfWeek.Saturday, ProduzSabado)
        }.Where(x => x.Produz).Select(x => x.Dia).ToHashSet();

    public void Alterar(int capacidadeDiaGramas, IReadOnlyCollection<DayOfWeek> diasDeProducao, int usuarioId)
    {
        if (capacidadeDiaGramas is <= 0 or > CapacidadeMaximaGramas)
            throw new RegraNegocioException("A produção por dia deve ser maior que zero e de no máximo 10.000 kg.");

        if (diasDeProducao.Count == 0)
            throw new RegraNegocioException("Marque ao menos um dia da semana.");

        CapacidadeDiaGramas = capacidadeDiaGramas;
        ProduzDomingo = diasDeProducao.Contains(DayOfWeek.Sunday);
        ProduzSegunda = diasDeProducao.Contains(DayOfWeek.Monday);
        ProduzTerca = diasDeProducao.Contains(DayOfWeek.Tuesday);
        ProduzQuarta = diasDeProducao.Contains(DayOfWeek.Wednesday);
        ProduzQuinta = diasDeProducao.Contains(DayOfWeek.Thursday);
        ProduzSexta = diasDeProducao.Contains(DayOfWeek.Friday);
        ProduzSabado = diasDeProducao.Contains(DayOfWeek.Saturday);
        AlteradoEm = DateTime.UtcNow;
        AlteradoPorId = usuarioId;
    }
}
