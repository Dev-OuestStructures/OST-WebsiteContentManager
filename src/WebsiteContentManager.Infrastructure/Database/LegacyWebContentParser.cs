using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Infrastructure.Database;

/// <summary>
/// Lit le contenu web enregistré par OST-Gestion (Etude.ChampsWeb) :
/// étiquette « type:champs_web_execution;id_projet:123 » et JSON
/// { titre, description, mission, afficher, featured, partenaires: [id…] }.
/// </summary>
internal static partial class LegacyWebContentParser
{
    public static (AffaireKind Kind, int Id)? ParseTags(string tags)
    {
        var match = TagPattern().Match(tags);
        if (!match.Success)
        {
            return null;
        }

        var kind = match.Groups["kind"].Value == "execution" ? AffaireKind.Execution : AffaireKind.Conception;
        return (kind, int.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture));
    }

    /// <summary>Contenu lisible, ou null si le JSON est absent ou abîmé (ignoré plutôt que bloquant).</summary>
    public static LegacyWebContent? ParseContent(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return new LegacyWebContent(
                Title: ReadString(root, "titre"),
                Description: ReadString(root, "description"),
                Mission: ReadString(root, "mission"),
                Displayed: ReadInt(root, "afficher") == 1,
                Featured: ReadInt(root, "featured") > 0 || ReadInt(root, "highlight") >= 10,
                VisiblePartnerIds: PartnerIds(root));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>OST-Gestion écrit parfois les nombres en texte (« "1" »).</summary>
    private static int ReadInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return 0;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(value.GetString(), CultureInfo.InvariantCulture, out var number) => number,
            JsonValueKind.True => 1,
            _ => 0,
        };
    }

    private static HashSet<int> PartnerIds(JsonElement root)
    {
        var ids = new HashSet<int>();
        if (root.TryGetProperty("partenaires", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var id) && id > 0)
                {
                    ids.Add(id);
                }
            }
        }

        return ids;
    }

    [GeneratedRegex(@"type:champs_web_(?<kind>execution|conception);id_projet:(?<id>\d+)")]
    private static partial Regex TagPattern();
}
