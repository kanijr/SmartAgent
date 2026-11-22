
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartAgent.Core.Agent;
using SmartAgent.Core.History;
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Security;
using SmartAgent.Desktop.Models;

namespace SmartAgent.Desktop.ViewModels;

public partial class ChatViewModel : ViewModelBase, IAgentInteraction
{
  private readonly IAgentService _agentService;
  private readonly IAgentSessionService _sessions;

  private readonly Dictionary<int, ActionCardViewModel> _actions = new();
  private ActionCardViewModel? _currentAction;

  private CancellationTokenSource? _executionCts;
  private int _loadVersion;

  private static readonly JsonSerializerOptions JsonOptions = new(
      JsonSerializerDefaults.Web)
  {
    Converters = { new JsonStringEnumConverter() }
  };

  public ObservableCollection<object> Items { get; } = new();

  public Func<Guid?, Task>? RunFinished { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SendCommand))]
  private string taskText = "";

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SendCommand))]
  private string workingDirectory = Environment.CurrentDirectory;

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SendCommand))]
  [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
  private bool isRunning;

  [ObservableProperty]
  private string statusText = "Готовий до роботи";

  [ObservableProperty]
  private string chatTitle = "Новий чат";

  [ObservableProperty]
  private Guid? sessionId;

  public bool CanChangeDirectory => SessionId is null && !IsRunning;

  public bool IsEmpty => Items.Count == 0;

  public ChatViewModel(
      IAgentService agentService,
      IAgentSessionService sessions)
  {
    _agentService = agentService;
    _sessions = sessions;

    Items.CollectionChanged += (_, _) =>
        OnPropertyChanged(nameof(IsEmpty));
  }

  partial void OnIsRunningChanged(bool value)
  {
    OnPropertyChanged(nameof(CanChangeDirectory));
  }

  partial void OnSessionIdChanged(Guid? value)
  {
    OnPropertyChanged(nameof(CanChangeDirectory));
  }

  public void SetWorkingDirectory(string path)
  {
    if (CanChangeDirectory)
      WorkingDirectory = path;
  }

  public void NewChat()
  {
    if (IsRunning)
      return;

    _loadVersion++;
    SessionId = null;
    ChatTitle = "Новий чат";
    TaskText = "";
    StatusText = "Готовий до роботи";

    _actions.Clear();
    _currentAction = null;
    Items.Clear();
  }

  public async Task LoadSessionAsync(
      Guid sessionId,
      string title,
      string workingDirectory)
  {
    if (IsRunning)
      return;

    int version = ++_loadVersion;

    var runs = await _sessions.GetRunsAsync(sessionId);
    var events = await _sessions.GetEventsAsync(sessionId);

    // Користувач міг вибрати іншу сесію,
    // поки попередня завантажувалася.
    if (version != _loadVersion)
      return;

    Items.Clear();
    _actions.Clear();
    _currentAction = null;

    foreach (var run in runs)
    {
      Items.Add(new UserMessageItem(run.UserTask));

      var runActions = new Dictionary<int, ActionCardViewModel>();

      foreach (var entry in events
          .Where(e => e.RunId == run.RunId)
          .OrderBy(e => e.Id))
      {
        ReplayEvent(entry, runActions);
      }

      foreach (var card in runActions.Values)
      {
        if (!card.HasResult)
          card.CompleteWithoutExecution(run.Status, run.Summary);
      }

      if (!string.IsNullOrWhiteSpace(run.Summary))
      {
        Items.Add(new AgentMessageItem(run.Summary));
      }
      else if (run.Status == "Running")
      {
        Items.Add(new AgentMessageItem(
            "Цей запуск не має підтвердженого завершення. " +
            "Його команди не буде автоматично виконано повторно."));
      }
    }

    SessionId = sessionId;
    ChatTitle = title;
    WorkingDirectory = workingDirectory;
    TaskText = "";
    StatusText = $"Завантажено запусків: {runs.Count}";
  }

  private void ReplayEvent(
      AgentHistoryEvent entry,
      Dictionary<int, ActionCardViewModel> actions)
  {
    if (Enum.TryParse<AgentProgressKind>(
        entry.Kind, out _))
    {
      var progress = JsonSerializer.Deserialize<AgentProgress>(
          entry.PayloadJson, JsonOptions);

      if (progress is not null)
        ApplyProgress(progress, actions);

      return;
    }

    if (entry.Kind is not (
        "ApprovalRequested" or
        "ApprovalGranted" or
        "ApprovalRejected"))
    {
      return;
    }

    using var document = JsonDocument.Parse(entry.PayloadJson);

    var root = document.RootElement;

    if (!actions.TryGetValue(
        entry.StepNumber, out var card))
    {
      return;
    }

    RiskAssessment? assessment = null;

    if (root.TryGetProperty("assessment", out var element) &&
        element.ValueKind == JsonValueKind.Object)
    {
      assessment = element.Deserialize<RiskAssessment>(
          JsonOptions);
    }

    bool? approved = entry.Kind switch
    {
      "ApprovalGranted" => true,
      "ApprovalRejected" => false,
      _ => null
    };

    card.SetApproval(assessment, approved);
  }

  private void ApplyProgress(
      AgentProgress progress,
      Dictionary<int, ActionCardViewModel> actions)
  {
    switch (progress.Kind)
    {
      case AgentProgressKind.ActionProposed:
        {
          if (progress.Decision is null)
            return;

          var card = new ActionCardViewModel(
              progress.Decision,
              progress.StepNumber);

          actions[progress.StepNumber] = card;
          Items.Add(card);
          _currentAction = card;
          break;
        }

      case AgentProgressKind.RiskAnalysis:
        {
          if (actions.TryGetValue(
              progress.StepNumber, out var card))
          {
            card.SetRiskAnalysis();
          }

          break;
        }

      case AgentProgressKind.CommandCompleted:
        {
          if (progress.Step is null)
            return;

          if (actions.TryGetValue(
              progress.StepNumber, out var card))
          {
            card.Complete(progress.Step);
          }

          break;
        }

      case AgentProgressKind.RiskAssessed:
        {
          if (progress.Assessment is not null &&
              actions.TryGetValue(
                  progress.StepNumber,
                  out var card))
          {
            card.SetRiskAssessment(progress.Assessment);
          }

          break;
        }
    }
  }

  private bool CanSend() =>
      !IsRunning &&
      !string.IsNullOrWhiteSpace(TaskText) &&
      !string.IsNullOrWhiteSpace(WorkingDirectory);

  private bool CanCancel() => IsRunning;

  [RelayCommand(CanExecute = nameof(CanSend))]
  private async Task SendAsync()
  {
    if (!Directory.Exists(WorkingDirectory))
    {
      StatusText = "Робочий каталог не існує.";
      return;
    }

    _loadVersion++;

    string task = TaskText.Trim();
    string directory = WorkingDirectory;

    TaskText = "";

    Items.Add(new UserMessageItem(task));

    _actions.Clear();
    _currentAction = null;

    using var cts = new CancellationTokenSource();
    _executionCts = cts;

    IsRunning = true;
    StatusText = "Агент працює...";

    try
    {
      var request = new AgentRequest(
          UserTask: task,
          System: SystemContext.Detect(directory),
          History: Array.Empty<AgentStep>(),
          SessionId: SessionId);

      var result = await _agentService.RunAsync(request, this, cts.Token);

      SessionId = result.SessionId;

      foreach (var card in _actions.Values)
      {
        if (!card.HasResult)
        {
          card.CompleteWithoutExecution(result.Status.ToString(), result.Message);
        }
      }

      string answer = string.IsNullOrWhiteSpace(result.Message)
          ? result.Status.ToString()
          : result.Message;

      Items.Add(new AgentMessageItem(answer));

      StatusText = result.Status switch
      {
        AgentRunStatus.Completed => "Завершено",
        AgentRunStatus.NeedsUserInput => "Очікується уточнення",
        AgentRunStatus.Rejected => "Дію відхилено",
        AgentRunStatus.Blocked => "Дію заблоковано",
        AgentRunStatus.StepLimitReached => "Досягнуто ліміту кроків",
        _ => "Завершено"
      };
    }
    catch (OperationCanceledException)
    {
      foreach (var card in _actions.Values)
        card.CompleteWithoutExecution("Cancelled");

      Items.Add(new AgentMessageItem("Виконання скасовано користувачем."));

      StatusText = "Скасовано";
    }
    catch (Exception ex)
    {
      foreach (var card in _actions.Values)
        card.CompleteWithoutExecution("Faulted");

      Items.Add(new AgentMessageItem($"Помилка виконання: {ex.Message}"));

      StatusText = "Помилка";
    }
    finally
    {
      _executionCts = null;
      IsRunning = false;

      if (RunFinished is not null)
        await RunFinished(SessionId);
    }
  }

  [RelayCommand(CanExecute = nameof(CanCancel))]
  private void Cancel()
  {
    StatusText = "Зупинення...";
    _executionCts?.Cancel();
  }

  public async Task ReportAsync(
      AgentProgress progress,
      CancellationToken cancellationToken)
  {
    await Dispatcher.UIThread.InvokeAsync(() =>
    {
      ApplyProgress(progress, _actions);

      if (progress.Kind == AgentProgressKind.Planning)
        StatusText = "Планування наступного кроку...";

      if (progress.Kind == AgentProgressKind.RiskAnalysis)
        StatusText = "Перевірка безпеки...";

      if (progress.Kind == AgentProgressKind.CommandCompleted)
        StatusText = "Аналіз результату...";
    });
  }

  public async Task<bool> ConfirmCommandAsync(
      AgentDecision decision,
      CommandReview review,
      RiskAssessment? assessment,
      CancellationToken cancellationToken)
  {
    ActionCardViewModel? card = null;

    await Dispatcher.UIThread.InvokeAsync(() =>
    {
      card = _currentAction;

      if (card is null ||
              !ReferenceEquals(card.Decision, decision))
      {
        throw new InvalidOperationException(
                "Не знайдено картку запропонованої дії.");
      }

      StatusText = "Очікування підтвердження...";
    });

    return await card!.RequestApprovalAsync(
        assessment, cancellationToken);
  }
}
