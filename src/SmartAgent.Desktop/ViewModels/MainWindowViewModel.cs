
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartAgent.Core.Execution;
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Desktop.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
  private readonly ICommandExecutor _executor;
  private CancellationTokenSource? _commandCts;

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(RunCommand))]
  private string commandText = "";

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(RunCommand))]
  private string workingDirectory = Environment.CurrentDirectory;

  [ObservableProperty]
  private string outputText = "Результат виконання з'явиться тут.";

  [ObservableProperty]
  private string statusText = "Готовий до роботи";

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(RunCommand))]
  [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
  private bool isRunning;

  public string ShellName { get; } =
      OperatingSystem.IsWindows() ? "PowerShell" : "Bash";

  public MainWindowViewModel(ICommandExecutor executor)
  {
    _executor = executor;
  }

  private bool CanRun()
  {
    return !IsRunning
        && !string.IsNullOrWhiteSpace(CommandText)
        && !string.IsNullOrWhiteSpace(WorkingDirectory);
  }

  private bool CanCancel() => IsRunning;

  [RelayCommand(CanExecute = nameof(CanRun))]
  private async Task RunAsync()
  {
    if (!Directory.Exists(WorkingDirectory))
    {
      StatusText = "Робочий каталог не існує.";
      return;
    }

    string commandText = CommandText;
    string workingDirectory = WorkingDirectory;

    using var cts = new CancellationTokenSource();
    _commandCts = cts;

    IsRunning = true;
    StatusText = "Виконується...";
    OutputText = $"> {commandText}\n\nОчікування результату...";

    try
    {
      var result = await _executor.ExecuteAsync(
          new ShellCommand(
              Text: commandText,
              WorkingDirectory: workingDirectory),
          cts.Token);

      var output = new StringBuilder();

      output.AppendLine($"> {commandText}");
      output.AppendLine();

      if (!string.IsNullOrEmpty(result.StandardOutput))
      {
        output.AppendLine(result.StandardOutput);
      }

      if (!string.IsNullOrEmpty(result.StandardError))
      {
        output.AppendLine("[STDERR]");
        output.AppendLine(result.StandardError);
      }

      if (result.OutputTruncated || result.ErrorTruncated)
      {
        output.AppendLine("[Вивід було скорочено]");
      }

      output.AppendLine();
      output.AppendLine($"Exit code: {result.ExitCode}");
      output.AppendLine(
          $"Duration: {result.Duration.TotalMilliseconds:F0} ms");

      OutputText = output.ToString();

      StatusText = result.TimedOut
          ? "Перевищено час виконання"
          : result.IsSuccessful
              ? "Команду виконано успішно"
              : $"Помилка виконання (код {result.ExitCode})";
    }
    catch (OperationCanceledException)
    {
      StatusText = "Виконання зупинено користувачем";
      OutputText += "\n\n[Виконання скасовано]";
    }
    catch (Exception ex)
    {
      StatusText = "Помилка запуску команди";
      OutputText += $"\n\n[ПОМИЛКА]\n{ex.Message}";
    }
    finally
    {
      _commandCts = null;
      IsRunning = false;
    }
  }

  [RelayCommand(CanExecute = nameof(CanCancel))]
  private void Cancel()
  {
    StatusText = "Зупинення процесу...";
    _commandCts?.Cancel();
  }

  [RelayCommand]
  private void ClearOutput()
  {
    OutputText = "";
    StatusText = "Готовий до роботи";
  }
}
