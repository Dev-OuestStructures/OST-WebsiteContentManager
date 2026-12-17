namespace WebsiteContentManager.Application.Editing;

/// <summary>Brouillon refusé avant tout envoi.</summary>
public sealed class DraftInvalidException(IReadOnlyList<string> errors)
    : Exception(string.Join(Environment.NewLine, errors))
{
    /// <summary>Messages compréhensibles par tous, un par problème.</summary>
    public IReadOnlyList<string> Errors { get; } = errors;
}
