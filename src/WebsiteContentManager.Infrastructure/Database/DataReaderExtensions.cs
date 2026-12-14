using System.Data.Common;
using System.Globalization;

namespace WebsiteContentManager.Infrastructure.Database;

/// <summary>Lecture tolérante des colonnes (NULL, types numériques variables selon la base).</summary>
internal static class DataReaderExtensions
{
    public static string? Text(this DbDataReader reader, string column)
    {
        var value = reader[column];
        return value is DBNull ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    public static int? NullableInt(this DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt32(reader[column], CultureInfo.InvariantCulture);

    public static long Long(this DbDataReader reader, string column) =>
        reader[column] is DBNull ? 0 : Convert.ToInt64(reader[column], CultureInfo.InvariantCulture);

    public static double Double(this DbDataReader reader, string column) =>
        reader[column] is DBNull ? 0 : Convert.ToDouble(reader[column], CultureInfo.InvariantCulture);

    public static bool Bool(this DbDataReader reader, string column) =>
        reader[column] is not DBNull && Convert.ToBoolean(reader[column], CultureInfo.InvariantCulture);

    public static DateTime? NullableDate(this DbDataReader reader, string column) =>
        reader[column] is DateTime date ? date : null;
}
