using System.Data.Common;
using MySqlConnector;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Infrastructure.Database;

/// <summary>
/// Lecture des affaires : 4 requêtes simples lancées en parallèle, puis
/// assemblage en mémoire. La base de production n'est jamais modifiée.
/// </summary>
internal sealed class MySqlAffaireReader(ReadOnlyConnectionFactory connections) : IAffaireReader
{
    public async Task<IReadOnlyList<Affaire>> ReadAllAsync(CancellationToken cancellationToken)
    {
        var affaires = Query(AffaireSql.Affaires, ReadAffaire, cancellationToken);
        var societes = Query(AffaireSql.Societes, ReadSociete, cancellationToken);
        var links = Query(AffaireSql.ConceptionLinks, ReadLink, cancellationToken);
        var webContents = Query(AffaireSql.LegacyWebContents, ReadWebContent, cancellationToken);
        await Task.WhenAll(affaires, societes, links, webContents).ConfigureAwait(false);

        var assembler = new AffaireAssembler(await societes, await links, await webContents);
        return assembler.Assemble(await affaires);
    }

    private async Task<List<T>> Query<T>(string sql, Func<DbDataReader, T> read, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new MySqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var rows = new List<T>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    private static AffaireRow ReadAffaire(DbDataReader reader) => new(
        Kind: reader.Text("Kind") ?? "execution",
        Id: reader.NullableInt("ID") ?? 0,
        Number: reader.NullableInt("Numero") ?? 0,
        Year: reader.NullableInt("Annee"),
        CreatedAt: reader.NullableDate("Date_creation"),
        Name: reader.Text("Nom_usuel"),
        City: reader.Text("Ville"),
        Geolocation: reader.Text("Geolocalisation"),
        Cost: reader.Long("Cout"),
        InvoicedRatio: reader.Double("Avancement_facture"),
        OtherPartners: reader.Text("Autres_intervenants"),
        Architect: reader.NullableInt("Architecte"),
        Architect2: reader.NullableInt("Architecte2"),
        Owner: reader.NullableInt("Maitre_ouvrages"),
        Owner2: reader.NullableInt("Maitre_ouvrages2"),
        Contractor: reader.NullableInt("Gros_oeuvres"),
        Contractor2: reader.NullableInt("Gros_oeuvres2"));

    private static SocieteRow ReadSociete(DbDataReader reader) => new(
        Id: reader.NullableInt("Id") ?? 0,
        Name: reader.Text("Nom") ?? string.Empty,
        FormerName: reader.Text("Ancien_nom"),
        ActivityId: reader.NullableInt("Activite") ?? 0,
        AllowedOnWebsite: reader.Bool("Web_Afficher"),
        ActivityLabel: reader.Text("ActiviteLabel"));

    private static LinkRow ReadLink(DbDataReader reader) =>
        new(reader.NullableInt("ID_affaire") ?? 0, reader.NullableInt("ID_cible") ?? 0);

    private static WebContentRow ReadWebContent(DbDataReader reader) =>
        new(reader.Text("Tags") ?? string.Empty, reader.Text("Contenu"));
}
