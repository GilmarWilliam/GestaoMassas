using GestaoMassas.Domain.Comum;

namespace GestaoMassas.Domain.Cadastros;

public class Produto
{
    public const int TamanhoNome = 100;

    // Limites técnicos: evitam erros de digitação absurdos e estouro nos cálculos.
    public const int PesoMaximoGramas = 1_000_000;
    public const decimal PrecoMaximo = 999_999.99m;
    public const int EstoqueSegurancaMaximo = 100_000;

    public int Id { get; private set; }
    public string Nome { get; private set; } = "";
    public int PesoGramas { get; private set; }
    public decimal PrecoVenda { get; private set; }

    /// <summary>Quantidade de rolos que se deseja manter pronta.</summary>
    public int EstoqueSeguranca { get; private set; }

    public bool Ativo { get; private set; } = true;

    /// <summary>Nome sem acentos nem maiúsculas. Garante que o nome seja único.</summary>
    public string NomeNormalizado { get; private set; } = "";

    private Produto() { }

    public Produto(string nome, int pesoGramas, decimal precoVenda, int estoqueSeguranca) =>
        Alterar(nome, pesoGramas, precoVenda, estoqueSeguranca, ativo: true);

    public void Alterar(string nome, int pesoGramas, decimal precoVenda, int estoqueSeguranca, bool ativo)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new RegraNegocioException("Informe o nome do produto.");

        if (pesoGramas is <= 0 or > PesoMaximoGramas)
            throw new RegraNegocioException("O peso deve ser maior que zero e de no máximo 1.000 kg.");

        if (precoVenda is <= 0 or > PrecoMaximo)
            throw new RegraNegocioException("O preço deve ser maior que zero e de no máximo R$ 999.999,99.");

        if (decimal.Round(precoVenda, 2) != precoVenda)
            throw new RegraNegocioException("O preço deve ter no máximo duas casas decimais.");

        if (estoqueSeguranca is < 0 or > EstoqueSegurancaMaximo)
            throw new RegraNegocioException("O estoque de segurança deve estar entre 0 e 100.000 rolos.");

        Nome = nome.Trim();
        NomeNormalizado = TextoDeBusca.Normalizar(Nome);
        PesoGramas = pesoGramas;
        PrecoVenda = precoVenda;
        EstoqueSeguranca = estoqueSeguranca;
        Ativo = ativo;
    }
}
