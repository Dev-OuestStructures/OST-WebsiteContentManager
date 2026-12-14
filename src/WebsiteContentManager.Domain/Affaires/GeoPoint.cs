using System.Globalization;

namespace WebsiteContentManager.Domain.Affaires;

public readonly record struct GeoPoint(double Latitude, double Longitude)
{
    public bool IsValid => Math.Abs(Latitude) <= 90 && Math.Abs(Longitude) <= 180;

    /// <summary>Lit la géolocalisation de la base : « 48.1173, -1.6778 ».</summary>
    public static GeoPoint? TryParse(string? text)
    {
        var parts = text?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts is not { Length: 2 })
        {
            return null;
        }

        var ok = double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                 & double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lng);
        var point = new GeoPoint(lat, lng);
        return ok && point.IsValid ? point : null;
    }
}
