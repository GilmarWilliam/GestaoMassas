using System.ComponentModel.DataAnnotations;
using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Cadastros;

namespace GestaoMassas.Application.Clientes;

public record FiltroClientes : FiltroPaginado
{
    /// <summary>Parte do nome ou do telefone.</summary>
    public string? Pesquisa { get; init; }

    /// <summary>Vazio traz ativos e inativos.</summary>
    public bool? Ativo { get; init; }
}

public record SalvarClienteRequest
{
    [Required(ErrorMessage = "Informe o nome do cliente.")]
    [MaxLength(Cliente.TamanhoNome, ErrorMessage = "O nome deve ter no máximo {1} caracteres.")]
    public string Nome { get; init; } = "";

    [MaxLength(Cliente.TamanhoTelefone, ErrorMessage = "O telefone deve ter no máximo {1} caracteres.")]
    public string? Telefone { get; init; }

    [MaxLength(Cliente.TamanhoEndereco, ErrorMessage = "O endereço deve ter no máximo {1} caracteres.")]
    public string? Endereco { get; init; }

    [MaxLength(Cliente.TamanhoObservacoes, ErrorMessage = "As observações devem ter no máximo {1} caracteres.")]
    public string? Observacoes { get; init; }
}

public record AtualizarClienteRequest : SalvarClienteRequest
{
    [Required(ErrorMessage = "Informe se o cliente está ativo.")]
    public bool? Ativo { get; init; }
}

public record ClienteResponse(
    int Id, string Nome, string? Telefone, string? Endereco, string? Observacoes, bool Ativo);
