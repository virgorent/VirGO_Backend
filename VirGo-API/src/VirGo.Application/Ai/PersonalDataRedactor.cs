using System.Text.RegularExpressions;

namespace VirGo.Application.Ai;

/// <summary>
/// Quita correos, teléfonos y números de tarjeta antes de mandar texto al modelo (spec 906, RNF-03).
/// El modelo nunca necesita esos datos para planear un evento.
/// </summary>
public static partial class PersonalDataRedactor
{
    public static string Redact(string text)
    {
        var result = EmailPattern().Replace(text, "[correo]");
        result = CardPattern().Replace(result, "[tarjeta]");
        return PhonePattern().Replace(result, "[teléfono]");
    }

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex EmailPattern();

    // 13 a 19 dígitos, con o sin espacios o guiones: números de tarjeta.
    [GeneratedRegex(@"\b(?:\d[ -]?){12,18}\d\b", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex CardPattern();

    // Teléfonos de 10 dígitos (México), con lada internacional opcional (+52) y separadores.
    [GeneratedRegex(@"(?<!\d)(?:\+\d{1,3}[ .-]?)?(?:\(?\d{2}\)?[ .-]?(?:\d[ .-]?){7}\d|\(?\d{3}\)?[ .-]?(?:\d[ .-]?){6}\d)(?!\d)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex PhonePattern();
}
