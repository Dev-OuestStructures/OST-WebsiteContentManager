namespace WebsiteContentManager.Application.Editing;

/// <summary>Étape de publication affichée à l'utilisateur.</summary>
/// <param name="Percent">De 0 à 100.</param>
public sealed record PublishProgress(string Step, int Percent);
