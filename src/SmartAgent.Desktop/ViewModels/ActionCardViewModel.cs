
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartAgent.Core.Agent;
using SmartAgent.Core.Security;

namespace SmartAgent.Desktop.ViewModels;

public partial class ActionCardViewModel : ObservableObject
{
  private TaskCompletionSource<bool>? _approval;

  public AgentDecision Decision { get; }
  public int StepNumber { get; }

  public string Title { get; }
  public string ActionText { get; }
  public string Explanation => Decision.Explanation;

  [ObservableProperty]
  private string status = "Запропоновано";

  [ObservableProperty]
  private string analysisReason = "";

  [ObservableProperty]
  private string riskImpact = "";

  [ObservableProperty]
  private string riskLevelText = "";

  [ObservableProperty]
  private bool hasRiskAssessment;

  [ObservableProperty]
  private bool hasRiskImpact;

  [ObservableProperty]
  private string securityNotice = "";

  [ObservableProperty]
  private bool hasSecurityNotice;

  public bool IsReadFileAction =>
      Decision.Type == AgentActionType.ReadFile;

  [ObservableProperty]
  private string approvalStatus = "";

  [ObservableProperty]
  private bool isAwaitingApproval;

  [ObservableProperty]
  private bool isExpanded;

  [ObservableProperty]
  private string standardOutput = "";

  [ObservableProperty]
  private string standardError = "";

  [ObservableProperty]
  private string resultInfo = "";

  [ObservableProperty]
  private bool hasResult;

  [ObservableProperty]
  private bool hasApproval;

  [ObservableProperty]
  private bool hasOutput;

  public ActionCardViewModel(
      AgentDecision decision,
      int stepNumber)
  {
    Decision = decision;
    StepNumber = stepNumber;

    Title = decision.Type switch
    {
      AgentActionType.ExecuteCommand => "Shell",
      AgentActionType.InspectDirectory => "Перегляд каталогу",
      AgentActionType.ReadFile => "Читання файлу",
      AgentActionType.FileExists => "Перевірка шляху",
      AgentActionType.WriteFiles => "Запис файлів",
      _ => "Інструмент"
    };

    ActionText = decision.Type switch
    {
      AgentActionType.ExecuteCommand => decision.Command,

      AgentActionType.WriteFiles => string.Join(
          "\n",
          decision.Entries?.Select(e =>
              $"{e.Kind.ToUpperInvariant()}: {e.Path}" +
              (e.Kind == "file" && e.Overwrite
                  ? " [перезапис]"
                  : ""))
          ?? []),

      _ => $"{decision.Type}: {decision.Path}"
    };
  }

  public void SetRiskAnalysis()
  {
    Status = "Перевірка безпеки";
  }

  public void SetApproval(
      RiskAssessment? assessment,
      bool? approved)
  {
    if (assessment is not null)
      SetRiskAssessment(assessment);

    HasApproval = true;

    if (approved is null)
    {
      ApprovalStatus = "Очікування дозволу";
      Status = "Очікування дозволу";
    }
    else
    {
      ApprovalStatus = approved.Value
          ? "Дозволено користувачем"
          : "Відхилено користувачем";

      Status = approved.Value
          ? "Дозволено"
          : "Відхилено";
    }
  }
  public bool ShowExplanation =>
    !HasRiskAssessment &&
    !string.IsNullOrWhiteSpace(Explanation);

  partial void OnHasRiskAssessmentChanged(bool value)
  {
    OnPropertyChanged(nameof(ShowExplanation));
  }

  public void SetRiskAssessment(RiskAssessment assessment)
  {
    HasRiskAssessment = true;

    AnalysisReason = assessment.Reason;
    RiskImpact = assessment.Impact;

    HasRiskImpact =
        !string.IsNullOrWhiteSpace(assessment.Impact);

    RiskLevelText = assessment.Severity switch
    {
      RiskSeverity.Low => "Ризик: низький",
      RiskSeverity.Medium => "Ризик: помірний",
      RiskSeverity.High => "Ризик: високий",
      RiskSeverity.Critical => "Ризик: критичний",
      _ => "Ризик не визначено"
    };
  }

  public void Complete(AgentStep step)
  {
    StandardOutput = step.StandardOutput;
    StandardError = step.StandardError;

    HasResult = true;
    HasOutput =
        !string.IsNullOrWhiteSpace(StandardOutput) ||
        !string.IsNullOrWhiteSpace(StandardError);

    Status = step.Succeeded ? "Успішно" : "Помилка";

    string exitCode = step.ExitCode is int code
        ? $"Код: {code} · "
        : "";

    ResultInfo = $"{exitCode}{step.Duration.TotalMilliseconds:F0} мс";

    if (step.TimedOut)
      ResultInfo += " · Таймаут";

    if (step.OutputTruncated || step.ErrorTruncated)
      ResultInfo += " · Вивід скорочено";

    if (!step.Succeeded)
      IsExpanded = true;
  }

  public void CompleteWithoutExecution(string runStatus, string? reason = null)
  {
    if (HasResult)
      return;

    Status = runStatus switch
    {
      "Blocked" => "Заблоковано",
      "Rejected" => "Відхилено",
      "Cancelled" => "Скасовано",
      "NeedsUserInput" => "Потрібне уточнення",
      "Faulted" => "Перервано помилкою",
      _ => "Не виконано"
    };

    if ((runStatus is "Blocked" or "NeedsUserInput") &&
        !HasRiskAssessment &&
        !string.IsNullOrWhiteSpace(reason))
    {
      SecurityNotice = reason;
      HasSecurityNotice = true;
    }
  }

  public async Task<bool> RequestApprovalAsync(
      RiskAssessment? assessment,
      CancellationToken cancellationToken)
  {
    var pending = new TaskCompletionSource<bool>(
        TaskCreationOptions.RunContinuationsAsynchronously);

    await Dispatcher.UIThread.InvokeAsync(() =>
    {
      if (_approval is not null)
        throw new InvalidOperationException("Інший дозвіл уже очікує рішення.");

      _approval = pending;
      IsAwaitingApproval = true;
      SetApproval(assessment, null);
    });

    try
    {
      bool approved = await pending.Task.WaitAsync(
          cancellationToken);

      await Dispatcher.UIThread.InvokeAsync(() =>
      {
        SetApproval(assessment, approved);
      });

      return approved;
    }
    finally
    {
      await Dispatcher.UIThread.InvokeAsync(() =>
      {
        if (ReferenceEquals(_approval, pending))
        {
          _approval = null;
          IsAwaitingApproval = false;
        }
      });
    }
  }

  [RelayCommand]
  private void Approve()
  {
    _approval?.TrySetResult(true);
  }

  [RelayCommand]
  private void Reject()
  {
    _approval?.TrySetResult(false);
  }

  public bool HasFilePlan =>
      Decision.Type == AgentActionType.WriteFiles &&
      Decision.Entries is { Count: > 0 };

  public string FilePlanText => string.Join(
      "\n\n",
      Decision.Entries?.Select(entry =>
          entry.Kind == "directory"
              ? $"--- DIRECTORY: {entry.Path} ---"
              : $"--- FILE: {entry.Path} ---\n{entry.Content}")
      ?? []);

  [ObservableProperty]
  private bool isFilePlanExpanded;

}
