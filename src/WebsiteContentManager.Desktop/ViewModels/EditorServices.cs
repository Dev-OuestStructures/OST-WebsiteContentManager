using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.Services;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Dépendances communes à tous les éditeurs (regroupées pour garder un constructeur lisible).</summary>
public sealed record EditorServices(
    ProjectPublisher Publisher,
    IPhotoLibrary Photos,
    ImagePreviewLoader Previews,
    IUserInteraction UserInteraction);
