using GestaoMassas.Domain.Comum;

namespace GestaoMassas.Domain.Cadastros;

public class Cliente
{
    public const int TamanhoNome = 150;
    public const int TamanhoTelefone = 30;
    public const int TamanhoEndereco = 300;
    public const int TamanhoObservacoes = 1000;

    public int Id { get; private set; }
    public string Nome { get; private set; } = "";
    public string? Telefone { get; private set; }
    public string? Endereco { get; private set; }
    public string? Observacoes { get; private set; }
    public bool Ativo { get; private set; } = true;

    /// <summary>Nome sem acentos e dígitos do telefone. Existe apenas para a pesquisa.</summary>
    public string TextoBusca { get; private set; } = "";

    private Cliente() { }

    public Cliente(string nome, string? telefone, string? endereco, string? observacoes) =>
        Alterar(nome, telefone, endereco, observacoes, ativo: true);

    public void Alterar(string nome, string? telefone, string? endereco, string? observacoes, bool ativo)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new RegraNegocioException("Informe o nome do cliente.");

        Nome = nome.Trim();
        Telefone = VazioParaNulo(telefone);
        Endereco = VazioParaNulo(endereco);
        Observacoes = VazioParaNulo(observacoes);
        Ativo = ativo;
        TextoBusca = $"{TextoDeBusca.Normalizar(Nome)} {TextoDeBusca.SomenteDigitos(Telefone ?? "")}".Trim();
    }

    private static string? VazioParaNulo(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
