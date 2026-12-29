namespace GestaoMassas.Domain.Comum;

/// <summary>
/// Violação de uma regra de negócio. A mensagem é exibida ao usuário,
/// portanto deve estar em português e sem termos técnicos.
/// </summary>
public class RegraNegocioException(string mensagem) : Exception(mensagem);
