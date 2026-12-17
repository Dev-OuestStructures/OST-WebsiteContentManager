namespace WebsiteContentManager.Domain.Matching;

/// <summary>
/// Recherche instantanée : chaque mot tapé doit se retrouver dans le texte
/// cherché, sans tenir compte des accents, de la casse ni de la ponctuation.
/// </summary>
public sealed class SearchQuery
{
    private readonly string[] words;

    private SearchQuery(string[] words) => this.words = words;

    /// <summary>Aucun mot : tout correspond.</summary>
    public bool IsEmpty => words.Length == 0;

    public static SearchQuery Parse(string? text) =>
        new(TextNormalizer.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Texte cherché, normalisé une fois pour toutes (à garder pour les recherches suivantes).</summary>
    public static string KeyOf(params object?[] parts) => TextNormalizer.Normalize(string.Join(' ', parts));

    /// <param name="searchKey">Texte obtenu par <see cref="KeyOf"/>.</param>
    public bool Matches(string searchKey) => words.All(word => searchKey.Contains(word, StringComparison.Ordinal));
}
