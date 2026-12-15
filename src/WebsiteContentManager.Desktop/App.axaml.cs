using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Desktop.ViewModels;
using WebsiteContentManager.Desktop.Views;

namespace WebsiteContentManager.Desktop;

public sealed partial class App : Avalonia.Application
{
    private ServiceProvider? services;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            services = CompositionRoot.Build(new UserInteraction(window));
            var viewModel = services.GetRequiredService<MainWindowViewModel>();
            window.DataContext = viewModel;
            desktop.MainWindow = window;
            var closing = new CancellationTokenSource();
            desktop.Exit += (_, _) =>
            {
                closing.Cancel();
                services?.Dispose();
            };
            _ = StartAsync(viewModel, closing.Token);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static async Task StartAsync(MainWindowViewModel viewModel, CancellationToken closing)
    {
        await viewModel.LoadCommand.ExecuteAsync(null);
        await viewModel.FollowWebsiteAsync(closing);
    }
}
