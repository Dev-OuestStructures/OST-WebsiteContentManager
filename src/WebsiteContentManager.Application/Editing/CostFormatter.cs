using System.Globalization;

namespace WebsiteContentManager.Application.Editing;

/// <summary>Coût affiché sur le site : « 12 000 000 € ».</summary>
public static class CostFormatter
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public static string Format(long euros) =>
        euros <= 0
            ? string.Empty
            // Espaces insécables de la culture remplacés par des espaces simples (affichage web).
            : euros.ToString("N0", French).Replace(' ', ' ').Replace(' ', ' ') + " €";
}
