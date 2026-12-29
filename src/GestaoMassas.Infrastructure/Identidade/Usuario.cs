using Microsoft.AspNetCore.Identity;

namespace GestaoMassas.Infrastructure.Identidade;

public class Usuario : IdentityUser<int>
{
    public required string Nome { get; set; }

    public bool Ativo { get; set; } = true;
}
