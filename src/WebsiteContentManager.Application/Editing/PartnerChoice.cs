using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Application.Editing;

/// <summary>Partenaire proposé pour la fiche, coché ou non.</summary>
/// <param name="FromDatabase">Société de l'affaire ; sinon nom saisi sur le site.</param>
public sealed record PartnerChoice(string Name, PartnerRole Role, bool Selected, bool FromDatabase);
