using System.ComponentModel.DataAnnotations;

namespace GestaoMassas.Api.Autenticacao;

public record LoginRequest(
    [Required(ErrorMessage = "Informe o usuário.")] string Login,
    [Required(ErrorMessage = "Informe a senha.")] string Senha);

public record UsuarioLogadoResponse(int Id, string Nome);
