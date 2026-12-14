using System.Text.RegularExpressions;

namespace WebsiteContentManager.Domain.Affaires;

/// <summary>
/// Numéro d'affaire tel qu'affiché partout chez Ouest Structures :
/// « 21-487 » pour une exécution (année sur 2 chiffres, numéro sur 3),
/// « P1540 » pour une conception.
/// </summary>
public sealed partial record AffaireCode
{
    private AffaireCode(string value) => Value = value;

    public string Value { get; }

    public static AffaireCode ForExecution(int year, int number) =>
        new($"{year % 100:00}-{number:000}");

    public static AffaireCode ForConception(int number) => new($"P{number:0000}");

    public static bool TryParse(string? text, out AffaireCode? code)
    {
        var trimmed = text?.Trim();
        code = trimmed is not null && Pattern().IsMatch(trimmed) ? new AffaireCode(trimmed) : null;
        return code is not null;
    }

    public static AffaireCode Parse(string text) =>
        TryParse(text, out var code) ? code! : throw new FormatException($"Numéro d'affaire invalide : « {text} »");

    public override string ToString() => Value;

    /// <summary>Même règle que le site (src/projects/project-catalog.ts).</summary>
    [GeneratedRegex(@"^(?:\d{2}-\d{3,4}|P\d{3,5})$")]
    private static partial Regex Pattern();
}
