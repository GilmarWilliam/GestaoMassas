namespace GestaoMassas.Application.Comum;

/// <summary>O registro pedido não existe. A mensagem é exibida ao usuário.</summary>
public class RegistroNaoEncontradoException(string mensagem) : Exception(mensagem);
