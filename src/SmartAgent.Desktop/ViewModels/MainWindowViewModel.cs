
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
using Avalonia.Threading;
using SmartAgent.Core.Security;
using SmartAgent.Core.History;
using System.Collections.ObjectModel;
using System.Linq;

namespace SmartAgent.Desktop.ViewModels;

public partial class MainWindowViewModel : ViewModelBase, IAgentInteraction
{
  private readonly ICommandExecutor _executor;
  private readonly IAgentService _agentService;
  private TaskCompletionSource<bool>? _pendingApproval;
  private CancellationTokenSource? _commandCts;
  private readonly IAgentSessionService _sessionService;

  [ObservableProperty]
  private string approvalRiskText = "";

  [ObservableProperty]
  private string approvalReason = "";

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(ApproveAgentCommand))]
  [NotifyCanExecuteChangedFor(nameof(RejectAgentCommand))]
  private bool isAwaitingApproval;

  [ObservableProperty]
  private string approvalExplanation = "";

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(RunCommand))]
  private string commandText = "";

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(RunCommand))]
  [NotifyCanExecuteChangedFor(nameof(StartAgentCommand))]
  private string workingDirectory = Environment.CurrentDirectory;

  [ObservableProperty]
  private string outputText = "Результат виконання з'явиться тут.";

  [ObservableProperty]
  private string statusText = "Готовий до роботи";

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(RunCommand))]
  [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
  [NotifyCanExecuteChangedFor(nameof(StartAgentCommand))]
  private bool isRunning;

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(StartAgentCommand))]
  private string taskText = "";

  [ObservableProperty]
  private string proposedCommand = "";

  public string ShellName { get; } =
      OperatingSystem.IsWindows() ? "PowerShell" : "Bash";

  public MainWindowViewModel(
    ICommandExecutor executor,
    IAgentService agentService,
    IAgentSessionService sessionService)
  {
    _executor = executor;
    _agentService = agentService;
    _sessionService = sessionService;
  }


  public ObservableCollection<AgentSessionSummary> Sessions
  { get; } = new();

  [ObservableProperty]
  private AgentSessionSummary? selectedSession;

  public bool CanSelectSession => !IsRunning;

  partial void OnSelectedSessionChanged(
      AgentSessionSummary? value)
  {
    if (value is not null)
      WorkingDirectory = value.WorkingDirectory;
  }

  partial void OnIsRunningChanged(bool value)
  {
    OnPropertyChanged(nameof(CanSelectSession));
  }

  [RelayCommand]
  public async Task RefreshSessionsAsync()
  {
    try
    {
      Guid? previousId = SelectedSession?.Id;

      var sessions =
          await _sessionService.GetSessionsAsync();

      Sessions.Clear();

      foreach (var session in sessions)
        Sessions.Add(session);

      SelectedSession = Sessions.FirstOrDefault(
          session => session.Id == previousId);
    }
    catch (Exception ex)
    {
      StatusText =
          $"Не вдалося завантажити сесії: {ex.Message}";
    }
  }

  [RelayCommand]
  private void NewSession()
  {
    if (IsRunning)
      return;

    SelectedSession = null;
    TaskText = "";
    OutputText = "";
    StatusText = "Нова сесія";
  }

  [RelayCommand]
  private async Task ShowSessionHistoryAsync()
  {
    if (IsRunning || SelectedSession is null)
      return;

    try
    {
      var events = await _sessionService.GetEventsAsync(
          SelectedSession.Id);

      OutputText =
          $"Історія: {SelectedSession.Title}\n\n" +
          string.Join("\n", events.Select(e =>
              $"[{e.CreatedAtUtc:yyyy-MM-dd HH:mm:ss} UTC] " +
              $"Крок {e.StepNumber}: {e.Kind}"));

      StatusText = $"Завантажено подій: {events.Count}";
    }
    catch (Exception ex)
    {
      StatusText =
          $"Помилка читання історії: {ex.Message}";
    }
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
    ProposedCommand = "";
    OutputText = "";
    StatusText = "Готовий до роботи";
  }


  private bool CanStartAgent()
  {
    return !IsRunning
        && !string.IsNullOrWhiteSpace(TaskText)
        && !string.IsNullOrWhiteSpace(WorkingDirectory);
  }

  [RelayCommand(CanExecute = nameof(CanStartAgent))]
  private async Task StartAgentAsync()
  {
    if (!Directory.Exists(WorkingDirectory))
    {
      StatusText = "Робочий каталог не існує.";
      return;
    }

    using var cts = new CancellationTokenSource();
    _commandCts = cts;

    IsRunning = true;
    IsAwaitingApproval = false;
    ProposedCommand = "";

    string taskText = TaskText;
    string workingDirectory = WorkingDirectory;

    OutputText = $"Завдання: {taskText}\n\n";
    StatusText = "AI-агент працює...";

    Guid? sessionToSelect = SelectedSession?.Id;
    try
    {
      var request = new AgentRequest(
          UserTask: taskText,
          System: SystemContext.Detect(workingDirectory),
          History: Array.Empty<AgentStep>(),
          SessionId: SelectedSession?.Id);

      AgentRunResult result =
          await _agentService.RunAsync(
              request,
              this,
              cts.Token);

      sessionToSelect = result.SessionId;
      TaskText = "";

      OutputText +=
          $"\n[ЗАВЕРШЕННЯ]\n{result.Message}\n" +
          $"Виконано команд: {result.History.Count}\n";

      StatusText = result.Status switch
      {
        AgentRunStatus.Completed => "AI-агент завершив завдання",

        AgentRunStatus.NeedsUserInput => "Потрібна відповідь користувача",

        AgentRunStatus.Rejected => "Завдання зупинено після відхилення команди",

        AgentRunStatus.Blocked => "Команду заблоковано політикою безпеки",

        AgentRunStatus.StepLimitReached => "Досягнуто ліміту кроків",

        _ => "Завдання завершено"
      };
    }
    catch (OperationCanceledException)
    {
      StatusText = "AI-завдання скасовано";
      OutputText += "\n[ВИКОНАННЯ СКАСОВАНО]\n";
    }
    catch (Exception ex)
    {
      StatusText = "Помилка виконання AI-завдання";
      OutputText += $"\n[ПОМИЛКА]\n{ex.Message}\n";
    }
    finally
    {
      _commandCts = null;
      IsRunning = false;

      await RefreshSessionsAsync();

      if (sessionToSelect is Guid sessionId)
      {
        SelectedSession = Sessions.FirstOrDefault(
            session => session.Id == sessionId);
      }

    }
  }


  public async Task<bool> ConfirmCommandAsync(
      AgentDecision decision,
      CommandReview review,
      CancellationToken cancellationToken)
  {
    var completion = new TaskCompletionSource<bool>(
        TaskCreationOptions.RunContinuationsAsynchronously);

    await Dispatcher.UIThread.InvokeAsync(() =>
    {
      if (_pendingApproval is not null)
        throw new InvalidOperationException(
            "Another approval request is pending.");

      _pendingApproval = completion;


      ProposedCommand = decision.Type switch
      {
        AgentActionType.ExecuteCommand =>
            decision.Command,

        AgentActionType.ReadFile =>
            $"read_file: {decision.Path}",

        _ => $"{decision.Type}: {decision.Path}"
      };

      ApprovalExplanation = decision.Explanation;
      IsAwaitingApproval = true;

      ApprovalRiskText = review.Risk switch
      {
        CommandRisk.Low => "Низький ризик",
        CommandRisk.Elevated => "Можливий підвищений ризик",
        CommandRisk.Unknown => "Ризик не визначено",
        _ => ""
      };

      ApprovalReason = review.Reason;

      StatusText = "Очікування підтвердження команди";
    });

    using var registration = cancellationToken.Register(
        () => completion.TrySetCanceled(cancellationToken));

    try
    {
      return await completion.Task;
    }
    finally
    {
      await Dispatcher.UIThread.InvokeAsync(() =>
      {
        if (ReferenceEquals(_pendingApproval, completion))
        {
          _pendingApproval = null;
          IsAwaitingApproval = false;
          ApprovalExplanation = "";
          ApprovalRiskText = "";
          ApprovalReason = "";
        }
      });
    }
  }

  private bool CanApproveAgent() => IsAwaitingApproval;

  [RelayCommand(CanExecute = nameof(CanApproveAgent))]
  private void ApproveAgent()
  {
    _pendingApproval?.TrySetResult(true);
  }

  private bool CanRejectAgent() => IsAwaitingApproval;

  [RelayCommand(CanExecute = nameof(CanRejectAgent))]
  private void RejectAgent()
  {
    _pendingApproval?.TrySetResult(false);
  }

  public async Task ReportAsync(
      AgentProgress progress,
      CancellationToken cancellationToken)
  {
    await Dispatcher.UIThread.InvokeAsync(() =>
    {
      switch (progress.Kind)
      {
        case AgentProgressKind.Planning:
          OutputText +=
              $"[КРОК {progress.StepNumber}] " +
              "Аналіз наступної дії...\n";
          break;

        case AgentProgressKind.ActionProposed:
          {
            var decision = progress.Decision;

            string action = decision?.Type switch
            {
              AgentActionType.ExecuteCommand =>
                  decision.Command,

              AgentActionType.InspectDirectory =>
                  $"inspect_directory({decision.Path})",

              AgentActionType.FileExists =>
                  $"file_exists({decision.Path})",

              AgentActionType.ReadFile =>
                  $"read_file({decision.Path})",

              _ => "Unknown action"
            };

            OutputText +=
                $"Пояснення: {progress.Message}\n" +
                $"Дія: {action}\n";

            break;
          }

        case AgentProgressKind.RiskAnalysis:
          OutputText +=
              $"[БЕЗПЕКА] {progress.Message}\n";
          StatusText = "Перевірка безпеки команди...";
          break;

        case AgentProgressKind.CommandCompleted:
          {
            if (progress.Step is null)
              break;

            var result = progress.Step;

            if (!string.IsNullOrWhiteSpace(
                result.StandardOutput))
            {
              OutputText +=
                  $"\n[STDOUT]\n{result.StandardOutput}\n";
            }

            if (!string.IsNullOrWhiteSpace(
                result.StandardError))
            {
              OutputText +=
                  $"\n[STDERR]\n{result.StandardError}\n";
            }

            OutputText +=
                $"\nExitCode: {result.ExitCode} | " +
                $"Duration: {result.Duration.TotalMilliseconds:F0} ms\n";

            if (result.TimedOut)
              OutputText += "[TIMEOUT]\n";

            if (result.OutputTruncated || result.ErrorTruncated)
              OutputText += "[OUTPUT TRUNCATED]\n";

            OutputText += "\n";
            break;
          }
      }
    });
  }


}
