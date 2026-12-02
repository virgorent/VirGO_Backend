using System.Globalization;
using System.Reflection;
using System.Text;

namespace VirGo.Application.Moderation;

/// <summary>
/// Detecta lenguaje ofensivo en texto libre (spec 104). Compara por palabra completa contra la lista
/// embebida <c>blocklist.txt</c>, después de normalizar acentos, números que imitan letras, letras
/// repetidas, letras separadas y plurales. Nunca guarda ni registra el texto revisado.
/// </summary>
public static class TextModeration
{
    public const string ErrorMessage = "Contiene palabras no permitidas.";

    private static readonly Lazy<Blocklist> List = new(Blocklist.Load);

    /// <summary>Agrega el error del campo si el texto es ofensivo y el campo aún no tiene otro error.</summary>
    public static void Check(IDictionary<string, string[]> errors, string field, string? value)
    {
        if (!errors.ContainsKey(field) && IsOffensive(value))
        {
            errors[field] = [ErrorMessage];
        }
    }

    public static bool IsOffensive(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var blocklist = List.Value;
        var tokens = Tokenize(Normalize(text));
        if (tokens.Any(blocklist.Matches))
        {
            return true;
        }

        // Letras sueltas seguidas («p u t a», «p.u.t.a») se prueban también juntas.
        return JoinSingleLetters(tokens).Any(blocklist.Matches);
    }

    private static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text.ToLowerInvariant())
        {
            if (character == 'ñ')
            {
                builder.Append(character);
                continue;
            }

            foreach (var part in character.ToString().Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(part) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(part);
                }
            }
        }

        return builder.ToString();
    }

    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        foreach (var character in text)
        {
            if (char.IsLetterOrDigit(character) || character is '@' or '$')
            {
                current.Append(character);
            }
            else
            {
                Flush(tokens, current);
            }
        }

        Flush(tokens, current);
        return tokens;
    }

    // Los números y símbolos solo se leen como letras dentro de una palabra que ya tiene letras:
    // «put4» es «puta», pero «15» sigue siendo un número.
    private static void Flush(List<string> tokens, StringBuilder current)
    {
        if (current.Length == 0)
        {
            return;
        }

        var token = current.ToString();
        current.Clear();
        if (token.Any(char.IsLetter))
        {
            token = string.Concat(token.Select(Unleet));
        }

        if (token.All(char.IsLetter))
        {
            tokens.Add(token);
        }
    }

    private static char Unleet(char character) => character switch
    {
        '4' or '@' => 'a',
        '3' => 'e',
        '1' => 'i',
        '0' => 'o',
        '5' or '$' => 's',
        '7' => 't',
        _ => character
    };

    private static IEnumerable<string> JoinSingleLetters(List<string> tokens)
    {
        var run = new StringBuilder();
        foreach (var token in tokens.Append(string.Empty))
        {
            if (token.Length == 1)
            {
                run.Append(token);
                continue;
            }

            if (run.Length >= 3)
            {
                yield return run.ToString();
            }

            run.Clear();
        }
    }

    private sealed class Blocklist
    {
        private readonly HashSet<string> words;
        private readonly string[] stems;

        private Blocklist(HashSet<string> words, string[] stems)
        {
            this.words = words;
            this.stems = stems;
        }

        public static Blocklist Load()
        {
            var assembly = typeof(TextModeration).Assembly;
            var name = assembly.GetManifestResourceNames().Single(resource => resource.EndsWith("blocklist.txt", StringComparison.Ordinal));
            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException("No se encontró la lista de moderación.");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var entries = reader.ReadToEnd()
                .Split('\n')
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#'))
                .ToArray();
            return new Blocklist(
                entries.Where(entry => !entry.EndsWith('*')).ToHashSet(StringComparer.Ordinal),
                entries.Where(entry => entry.EndsWith('*')).Select(entry => entry.TrimEnd('*')).ToArray());
        }

        public bool Matches(string token) => Variants(token).Any(Contains);

        private bool Contains(string candidate) =>
            words.Contains(candidate) || stems.Any(stem => candidate.StartsWith(stem, StringComparison.Ordinal));

        // La palabra tal cual, con repeticiones reducidas a una y a dos letras, y sin plural.
        private static IEnumerable<string> Variants(string token)
        {
            foreach (var form in new[] { token, Collapse(token, 1), Collapse(token, 2) }.Distinct(StringComparer.Ordinal))
            {
                yield return form;
                if (form.Length > 4 && form.EndsWith("es", StringComparison.Ordinal))
                {
                    yield return form[..^2];
                }

                if (form.Length > 3 && form.EndsWith('s'))
                {
                    yield return form[..^1];
                }
            }
        }

        private static string Collapse(string token, int keep)
        {
            var builder = new StringBuilder(token.Length);
            var run = 0;
            for (var index = 0; index < token.Length; index++)
            {
                run = index > 0 && token[index] == token[index - 1] ? run + 1 : 1;
                if (run <= keep)
                {
                    builder.Append(token[index]);
                }
            }

            return builder.ToString();
        }
    }
}
