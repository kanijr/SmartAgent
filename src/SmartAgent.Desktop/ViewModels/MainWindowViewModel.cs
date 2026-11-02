
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartAgent.Core.Agent;
using SmartAgent.Core.Execution;
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Desktop.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
  private readonly ICommandExecutor _executor;
  private readonly ILlmClient _llmClient;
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
  [NotifyCanExecuteChangedFor(nameof(PlanTaskCommand))]
  [NotifyCanExecuteChangedFor(nameof(UseProposedCommandCommand))]
  private bool isRunning;

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(PlanTaskCommand))]
  private string taskText = "";

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(UseProposedCommandCommand))]
  private string proposedCommand = "";

  public string ShellName { get; } =
      OperatingSystem.IsWindows() ? "PowerShell" : "Bash";

  public MainWindowViewModel(ICommandExecutor executor, ILlmClient llmClient)
  {
    _executor = executor;
    _llmClient = llmClient;
  }

  private bool CanRun()
  {
    return !IsRunning
        && !string.IsNullOrWhiteSpace(CommandText)
        && !string.IsNullOrWhiteSpace(WorkingDirectory);
  }

  private bool CanCancel() => IsRunning;

  private bool CanPlan()
  {
    return !IsRunning
        && !string.IsNullOrWhiteSpace(TaskText)
        && !string.IsNullOrWhiteSpace(WorkingDirectory);
  }

  [RelayCommand(CanExecute = nameof(CanPlan))]
  private async Task PlanTaskAsync()
  {
    if (!Directory.Exists(WorkingDirectory))
    {
      StatusText = "Робочий каталог не існує.";
      return;
    }

    using var cts = new CancellationTokenSource();
    _commandCts = cts;

    IsRunning = true;
    ProposedCommand = "";

    StatusText = "Очікування відповіді LLM...";
    OutputText = "Аналіз завдання...";

    try
    {
      var request = new AgentRequest(
          UserTask: TaskText,
          System: SystemContext.Detect(WorkingDirectory),
          History: Array.Empty<AgentStep>());

      var decision = await _llmClient.GetNextActionAsync(
          request,
          cts.Token);

      switch (decision.Type)
      {
        case AgentActionType.ExecuteCommand:
          ProposedCommand = decision.Command;

          OutputText =
              $"Пояснення:\n{decision.Explanation}\n\n" +
              $"Запропонована команда:\n{decision.Command}\n\n" +
              "Команду ще НЕ виконано.";

          StatusText = "LLM запропонувала наступну дію";
          break;

        case AgentActionType.AskUser:
          OutputText =
              $"Пояснення:\n{decision.Explanation}\n\n" +
              $"Питання:\n{decision.Message}";

          StatusText = "Потрібне уточнення";
          break;

        case AgentActionType.Finish:
          OutputText =
              $"Пояснення:\n{decision.Explanation}\n\n" +
              $"Відповідь:\n{decision.Message}";

          StatusText = "LLM завершила аналіз";
          break;
      }
    }
    catch (OperationCanceledException)
    {
      StatusText = "Запит до LLM скасовано";
      OutputText = "[Запит скасовано]";
    }
    catch (Exception ex)
    {
      StatusText = "Помилка LLM";
      OutputText = $"[ПОМИЛКА]\n{ex.Message}";
    }
    finally
    {
      _commandCts = null;
      IsRunning = false;
    }
  }

  private bool CanUseProposedCommand()
  {
    return !IsRunning &&
        !string.IsNullOrWhiteSpace(ProposedCommand);
  }

  [RelayCommand(CanExecute = nameof(CanUseProposedCommand))]
  private void UseProposedCommand()
  {
    CommandText = ProposedCommand;
  }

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
    ProposedCommand = "";
    OutputText = "";
    StatusText = "Готовий до роботи";
  }
}
