using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace WebsiteContentManager.Desktop.Services;

/// <summary>Implémentation Avalonia de <see cref="IUserInteraction"/>, rattachée à la fenêtre principale.</summary>
public sealed class UserInteraction(Window owner) : IUserInteraction
{
    private static readonly FilePickerFileType Images = new("Images")
    {
        Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp"],
    };

    public async Task<bool> ConfirmAsync(string title, string message, string confirmLabel)
    {
        var dialog = BuildConfirmDialog(title, message, confirmLabel);
        return await dialog.ShowDialog<bool>(owner);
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

    private static Window BuildConfirmDialog(string title, string message, string confirmLabel)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 440,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var confirm = new Button { Content = confirmLabel, Classes = { "accent" }, IsDefault = true };
        var cancel = new Button { Content = "Annuler", IsCancel = true };
        confirm.Click += (_, _) => dialog.Close(true);
        cancel.Click += (_, _) => dialog.Close(false);
        dialog.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 20,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { cancel, confirm },
                },
            },
        };
        return dialog;
    }
}
