namespace WebsiteContentManager.Infrastructure.Database;

/// <summary>
/// Requêtes de lecture de la base de gestion. Tout le schéma utilisé par
/// l'application est ici : en cas d'évolution de la base, c'est le seul
/// fichier à adapter. Uniquement des SELECT (la session est de plus en
/// lecture seule, voir ReadOnlyConnectionFactory).
/// </summary>
internal static class AffaireSql
{
    /// <summary>Exécutions et conceptions, avec les colonnes utiles au site.</summary>
    public const string Affaires = """
        SELECT 'execution' AS Kind, e.ID, e.Numero, e.Annee, e.Date_creation, e.Nom_usuel, e.Ville,
               e.Geolocalisation, e.Cout, e.Avancement_facture, e.Autres_intervenants,
               e.Architecte, e.Architecte2, e.Maitre_ouvrages, e.Maitre_ouvrages2,
               e.Gros_oeuvres, e.Gros_oeuvres2
        FROM executions e
        UNION ALL
        SELECT 'conception', c.ID, c.Numero, c.Annee, c.Date_creation, c.Nom_usuel, c.Ville,
               c.Geolocalisation, c.Cout, c.Avancement_facture, c.Autres_intervenants,
               c.Architecte, c.Architecte2, c.Maitre_ouvrages, c.Maitre_ouvrages2,
               NULL, NULL
        FROM conceptions c
        """;

    /// <summary>Sociétés (partenaires) avec le libellé de leur activité.</summary>
    public const string Societes = """
        SELECT s.Id, s.Nom, s.Ancien_nom, s.Activite, s.Web_Afficher, a.Label AS ActiviteLabel
        FROM societes s
        LEFT JOIN activites a ON a.ID = s.Activite
        """;

    /// <summary>Liens exécution → conception (mission « APD/PRO + EXE »).</summary>
    public const string ConceptionLinks = """
        SELECT ID_affaire, ID_cible
        FROM affaires_liens
        WHERE Table_cible = 'conceptions' AND ID_cible > 0
        """;

    /// <summary>Contenu web saisi dans OST-Gestion (JSON), un par affaire.</summary>
    public const string LegacyWebContents = """
        SELECT Tags, Contenu
        FROM contenus_divers
        WHERE Tags LIKE 'type:champs_web_%'
        """;
}
