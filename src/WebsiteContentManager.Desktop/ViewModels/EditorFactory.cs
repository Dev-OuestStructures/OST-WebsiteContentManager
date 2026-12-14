using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Crée les fiches d'édition avec leurs dépendances.</summary>
public sealed class EditorFactory(
    ProjectPublisher publisher,
    IPhotoLibrary photos,
    ImagePreviewLoader previews,
    IUserInteraction userInteraction)
{
    private readonly EditorServices services = new(publisher, photos, previews, userInteraction);

    public ProjectEditorViewModel Create(CatalogEntry entry, IReadOnlyList<Category> types, IReadOnlyList<Category> materials) =>
        new(entry, types, materials, services);
}
