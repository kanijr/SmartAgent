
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
  private string approvalReason = "";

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
      _ => "Інструмент"
    };

    ActionText = decision.Type switch
    {
      AgentActionType.ExecuteCommand => decision.Command,
      _ => $"{decision.Type}: {decision.Path}"
    };
  }

  public void SetRiskAnalysis()
  {
    Status = "Перевірка безпеки";
  }

  public void SetApproval(
      CommandReview review,
      bool? approved)
  {
    HasApproval = true;
    ApprovalReason = review.Reason;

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
    if (runStatus is "Blocked" or "NeedsUserInput")
    {
      HasApproval = true;

      ApprovalStatus = runStatus == "Blocked"
          ? "Дію заблоковано"
          : "Потрібне уточнення";

      if (!string.IsNullOrWhiteSpace(reason))
        ApprovalReason = reason;
    }
  }

  public async Task<bool> RequestApprovalAsync(
      CommandReview review,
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
      SetApproval(review, null);
    });

    try
    {
      bool approved = await pending.Task.WaitAsync(
          cancellationToken);

      await Dispatcher.UIThread.InvokeAsync(() =>
      {
        SetApproval(review, approved);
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
}
