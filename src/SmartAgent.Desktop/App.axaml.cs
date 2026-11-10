
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using SmartAgent.Desktop.Bootstrap;
using SmartAgent.Desktop.ViewModels;
using SmartAgent.Desktop.Views;

namespace SmartAgent.Desktop;

public partial class App : Application
{
  private ServiceProvider? _services;

  public override void Initialize()
  {
    AvaloniaXamlLoader.Load(this);
  }

  public override void OnFrameworkInitializationCompleted()
  {
    var services = new ServiceCollection();

    services.AddSmartAgent();

    _services = services.BuildServiceProvider();


    if (ApplicationLifetime is
        IClassicDesktopStyleApplicationLifetime desktop)
    {
      var viewModel =
          _services.GetRequiredService<MainWindowViewModel>();

      desktop.MainWindow = new MainWindow
      {
        DataContext = viewModel
      };

      desktop.MainWindow.Opened += async (_, _) =>
      {
        await viewModel.RefreshSessionsAsync();
      };

      desktop.Exit += (_, _) => _services?.Dispose();
    }

    base.OnFrameworkInitializationCompleted();
  }
}
