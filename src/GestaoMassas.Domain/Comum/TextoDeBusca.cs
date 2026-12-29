using System.Globalization;
using System.Text;

namespace GestaoMassas.Domain.Comum;

/// <summary>Prepara textos para pesquisa sem diferenciar acentos nem maiúsculas.</summary>
public static class TextoDeBusca
{
    public static string Normalizar(string texto)
    {
        var semAcentos = texto.Trim().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);

        return string.Concat(semAcentos).ToUpperInvariant();
    }

    /// <summary>"(19) 99999-1234" pesquisa pelos dígitos; qualquer outro texto, pelo nome.</summary>
    public static string PrepararTermo(string pesquisa)
    {
        var digitos = SomenteDigitos(pesquisa);
        var pareceTelefone = digitos.Length > 0 && pesquisa.All(c => char.IsAsciiDigit(c) || " ()-+.".Contains(c));

        return pareceTelefone ? digitos : Normalizar(pesquisa);
    }

    public static string SomenteDigitos(string texto) => string.Concat(texto.Where(char.IsAsciiDigit));
}
