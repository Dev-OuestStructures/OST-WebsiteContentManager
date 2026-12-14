using MySqlConnector;

namespace WebsiteContentManager.Infrastructure.Database;

/// <summary>
/// Connexions à la base de production, verrouillées en lecture seule par
/// MySQL lui-même (SET SESSION TRANSACTION READ ONLY) : même une requête
/// d'écriture ajoutée par erreur serait refusée par le serveur.
/// </summary>
internal sealed class ReadOnlyConnectionFactory(DatabaseOptions options)
{
    public async Task<MySqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            throw new InvalidOperationException(
                "Chaîne de connexion absente : renseignez Database:ConnectionString dans appsettings.Local.json.");
        }

        var builder = new MySqlConnectionStringBuilder(options.ConnectionString)
        {
            AllowLoadLocalInfile = false,
            AllowUserVariables = false,
            // Dates « 0000-00-00 » de la base : lues comme DateTime.MinValue au lieu de lever une erreur.
            ConvertZeroDateTime = true,
            ConnectionTimeout = 10,
            DefaultCommandTimeout = 60,
        };
        var connection = new MySqlConnection(builder.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using var readOnly = new MySqlCommand("SET SESSION TRANSACTION READ ONLY", connection);
            await readOnly.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
