using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Catalog;
using WebsiteContentManager.Application.Matching;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Matching;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Rapprochement des projets du site (importés de WordPress) avec les
/// affaires : propositions automatiques, vérification, puis validation en lot.
/// </summary>
public sealed partial class MatchingViewModel(MatchingService matching) : ObservableObject
{
    /// <summary>Affaires proposées au plus par une recherche manuelle.</summary>
    private const int MaxSearchResults = 12;

    private IReadOnlyList<Affaire> freeAffaires = [];

    public ObservableCollection<MatchRowViewModel> Rows { get; } = [];

    /// <summary>Rapprochements enregistrés : le catalogue doit être rechargé.</summary>
    public event EventHandler? Linked;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LinkCheckedCommand))]
    private bool isLinking;

    [ObservableProperty]
    private string? message;

    public int PendingCount => Rows.Count;
    public bool HasPending => Rows.Count > 0;
    public int CertainCount => Rows.Count(row => row.IsCertain);

    public void Load(CatalogSnapshot snapshot)
    {
        var previouslyFree = freeAffaires;
        freeAffaires = snapshot.Entries.Where(e => e.Affaire is not null && e.Project is null).Select(e => e.Affaire!).ToList();
        var projects = snapshot.Entries.Where(e => e.Affaire is null).Select(e => e.Project!).OrderBy(p => p.Position).ToList();
        if (Rows.Select(row => row.Project).SequenceEqual(projects, SameProject.Instance)
            && freeAffaires.Select(affaire => affaire.Code).SequenceEqual(previouslyFree.Select(affaire => affaire.Code)))
        {
            // Rien de neuf à rapprocher : les cases cochées et les recherches en cours restent.
            return;
        }

        var proposals = matching.Propose(snapshot).ToDictionary(p => p.Project.Slug);
        var known = Rows.Where(row => row.HasAffaire && IsStillPossible(row)).ToDictionary(row => row.Project.Slug);
        Rows.Clear();
        foreach (var project in projects)
        {
            Rows.Add(known.TryGetValue(project.Slug, out var row) && SameProject.Instance.Equals(row.Project, project)
                ? row
                : new MatchRowViewModel(project, proposals.GetValueOrDefault(project.Slug), Search));
        }

        Message = Rows.Count == 0 ? "Tous les projets du site sont reliés à une affaire." : null;
        NotifyCounts();
    }

    /// <summary>L'affaire choisie n'a pas été prise par un autre projet entre-temps.</summary>
    private bool IsStillPossible(MatchRowViewModel row) =>
        freeAffaires.Any(free => free.Code == row.Affaire?.Code);

    private void NotifyCounts()
    {
        OnPropertyChanged(nameof(PendingCount));
        OnPropertyChanged(nameof(HasPending));
        OnPropertyChanged(nameof(CertainCount));
    }

    [RelayCommand]
    private void CheckAllCertain()
    {
        foreach (var row in Rows)
        {
            row.IsChecked = row.IsCertain;
        }
    }

    private bool CanLink() => !IsLinking;

    /// <summary>Enregistre sur le site les rapprochements cochés, un par un.</summary>
    [RelayCommand(CanExecute = nameof(CanLink))]
    private async Task LinkCheckedAsync()
    {
        var checkedRows = Rows.Where(row => row.IsChecked && row.Affaire is not null).ToList();
        if (checkedRows.Count == 0)
        {
            Message = "Cochez au moins un rapprochement.";
            return;
        }

        IsLinking = true;
        var failures = 0;
        foreach (var row in checkedRows)
        {
            try
            {
                await matching.LinkAsync(row.Project, row.Affaire!.Code, CancellationToken.None);
                Rows.Remove(row);
            }
            catch (Exception exception)
            {
                row.Error = exception.Message;
                failures++;
            }
        }

        IsLinking = false;
        Message = failures == 0
            ? $"{checkedRows.Count} projet(s) relié(s) à leur affaire."
            : $"{checkedRows.Count - failures} relié(s), {failures} en erreur (voir les lignes en rouge).";
        NotifyCounts();
        Linked?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Recherche d'une affaire libre (pour choisir à la main).</summary>
    private IReadOnlyList<Affaire> Search(string text)
    {
        var query = SearchQuery.Parse(text);
        if (query.IsEmpty)
        {
            return [];
        }

        return freeAffaires
            .Where(affaire => query.Matches(SearchQuery.KeyOf(affaire.Code, affaire.Name, affaire.City, affaire.Year)))
            .OrderByDescending(affaire => affaire.Year)
            .Take(MaxSearchResults)
            .ToList();
    }

    /// <summary>Projet inchangé pour le rapprochement (le rang sur le site ne compte pas).</summary>
    private sealed class SameProject : EqualityComparer<WebProject>
    {
        public static readonly SameProject Instance = new();

        public override bool Equals(WebProject? x, WebProject? y) =>
            x is not null && y is not null && x.Slug == y.Slug && x.Content.HasSameContentAs(y.Content);

        public override int GetHashCode(WebProject project) => project.Slug.GetHashCode(StringComparison.Ordinal);
    }
}
