using System.Globalization;
using System.Text;

namespace WebsiteContentManager.Domain.Matching;

/// <summary>Comparaison de libellés indépendante des accents, de la casse et de la ponctuation.</summary>
public static class TextNormalizer
{
    /// <summary>Mots trop courants pour distinguer deux projets.</summary>
    private static readonly HashSet<string> StopWords =
    [
        "de", "du", "des", "la", "le", "les", "l", "d", "et", "a", "au", "aux", "en", "sur", "pour", "rue",
    ];

    /// <summary>« Collège Public MELESSE (35) » → « college public melesse 35 ».</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var previousIsSpace = true;
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
                previousIsSpace = false;
            }
            else if (!previousIsSpace)
            {
                builder.Append(' ');
                previousIsSpace = true;
            }
        }

        return builder.ToString().Trim();
    }

    /// <summary>Mots significatifs (sans mots vides ni lettres isolées).</summary>
    public static IReadOnlySet<string> Tokens(string? text) =>
        Normalize(text)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Length > 1 && !StopWords.Contains(word))
            .ToHashSet();

    /// <summary>Indice de Dice entre deux ensembles de mots (0 = rien en commun, 1 = identiques).</summary>
    public static double Similarity(IReadOnlySet<string> left, IReadOnlySet<string> right)
    {
        if (left.Count == 0 || right.Count == 0)
        {
            return 0;
        }

        var common = left.Count(right.Contains);
        return 2.0 * common / (left.Count + right.Count);
    }
}
