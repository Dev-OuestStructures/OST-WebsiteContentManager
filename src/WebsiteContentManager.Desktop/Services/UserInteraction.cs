using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using WebsiteContentManager.Application.Editing;

namespace WebsiteContentManager.Desktop.Services;

/// <summary>Implémentation Avalonia de <see cref="IUserInteraction"/>, rattachée à la fenêtre principale.</summary>
public sealed class UserInteraction(Window owner) : IUserInteraction
{
    private static readonly FilePickerFileType Images = new("Images")
    {
        Patterns = [.. ImageFormats.Extensions.Select(extension => "*" + extension)],
    };

    public async Task<bool> ConfirmAsync(string title, string message, string confirmLabel)
    {
        var dialog = BuildDialog(title, message, confirmLabel, input: null);
        return await dialog.ShowDialog<bool>(owner);
    }

    public async Task<int?> AskNumberAsync(string title, string message, int value, int minimum, int maximum, string confirmLabel)
    {
        var input = new NumericUpDown
        {
            Value = value,
            Minimum = minimum,
            Maximum = maximum,
            Increment = 1,
            FormatString = "0",
            Width = 160,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        var dialog = BuildDialog(title, message, confirmLabel, input);
        dialog.Opened += (_, _) => input.Focus();
        return await dialog.ShowDialog<bool>(owner) ? (int?)input.Value : null;
    }

    public async Task<IReadOnlyList<string>> PickImagesAsync(string? startFolder)
    {
        var start = startFolder is not null && Directory.Exists(startFolder)
            ? await owner.StorageProvider.TryGetFolderFromPathAsync(startFolder)
            : null;
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Ajouter des photos",
            AllowMultiple = true,
            FileTypeFilter = [Images],
            SuggestedStartLocation = start,
        });
        return files.Select(file => file.TryGetLocalPath()).OfType<string>().ToList();
    }

    public void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    public void OpenFolder(string path) => Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });

    private Window BuildDialog(string title, string message, string confirmLabel, Control? input)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            Classes = { "dialog" },
            Icon = owner.Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var confirm = new Button { Content = confirmLabel, Classes = { "accent" }, IsDefault = true };
        var cancel = new Button { Content = "Annuler", IsCancel = true };
        confirm.Click += (_, _) => dialog.Close(true);
        cancel.Click += (_, _) => dialog.Close(false);

        var body = new StackPanel { Margin = new Thickness(26, 24), Spacing = 14 };
        body.Children.Add(new TextBlock { Text = title, Classes = { "cardTitle" } });
        body.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        if (input is not null)
        {
            body.Children.Add(input);
        }

        body.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0),
            Spacing = 8,
            Children = { cancel, confirm },
        });
        dialog.Content = body;
        return dialog;
    }
}
