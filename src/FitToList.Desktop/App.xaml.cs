using System.Windows;
using System.Windows.Threading;
using FitToList.Core.Batch;
using FitToList.Core.Files;
using FitToList.Core.History;
using FitToList.Core.Imaging;
using FitToList.Core.Settings;
using FitToList.Desktop.Services;
using FitToList.Desktop.ViewModels;
using FitToList.Desktop.Views;
using Microsoft.Extensions.DependencyInjection;

namespace FitToList.Desktop;

public partial class App : Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _services = ConfigureServices();
        _services.GetRequiredService<MainWindow>().Show();

        // A folder or photo passed on the command line ("Open with", or dropped onto the .exe).
        if (e.Args.Length > 0)
        {
            _services.GetRequiredService<MainViewModel>().OpenPath(e.Args[0]);
        }
        else
        {
            _services.GetRequiredService<MainViewModel>().OpenLastFolder();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // Core
        services.AddSingleton(_ => new SettingsStore());
        services.AddSingleton(_ => new SavedCopiesStore());
        services.AddSingleton(_ => new OutputFolderResolver());
        services.AddSingleton<IImageProcessor, MagickImageProcessor>();
        services.AddSingleton<BatchProcessor>();

        // Desktop
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"Something went wrong:\n\n{e.Exception.Message}",
            "Fit To List",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
