using CommunityToolkit.Mvvm.ComponentModel;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Matching;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Un projet du site à relier : proposition automatique ou choix manuel.</summary>
public sealed partial class MatchRowViewModel : ObservableObject
{
    private readonly Func<string, IReadOnlyList<Affaire>> search;

    /// <param name="search">Recherche d'une affaire libre, pour choisir à la main.</param>
    public MatchRowViewModel(WebProject project, MatchProposal? proposal, Func<string, IReadOnlyList<Affaire>> search)
    {
        this.search = search;
        Project = project;
        affaire = proposal?.Affaire;
        Reason = proposal?.Reason ?? "Aucune affaire ressemblante : choisissez-la ci-dessous.";
        Score = proposal?.Score ?? 0;
        isChecked = proposal?.Confidence == MatchConfidence.Certain;
    }

    public WebProject Project { get; }
    public string ProjectTitle => Project.Content.Title;
    public int ProjectYear => Project.Content.Year;
    public string Reason { get; }
    public double Score { get; }
    public bool IsCertain => Score >= MatchProposal.CertainThreshold;
    public string ScoreLabel => Score > 0 ? $"{Score:P0}" : "—";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AffaireLabel), nameof(HasAffaire))]
    private Affaire? affaire;

    public string AffaireLabel => Affaire?.DisplayName ?? "Aucune affaire choisie";
    public bool HasAffaire => Affaire is not null;

    [ObservableProperty]
    private bool isChecked;

    [ObservableProperty]
    private string? error;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchResults))]
    private IReadOnlyList<Affaire> searchResults = [];

    public bool HasSearchResults => SearchResults.Count > 0;

    [ObservableProperty]
    private Affaire? selectedResult;

    partial void OnSearchTextChanged(string value) => SearchResults = search(value);

    partial void OnSelectedResultChanged(Affaire? value)
    {
        if (value is not null)
        {
            Affaire = value;
            IsChecked = true;
            SearchText = string.Empty;
        }
    }
}
