
using SmartAgent.Core.Agent;
using SmartAgent.Core.History;
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Security;

namespace SmartAgent.Core.Services;

public sealed class PersistedAgentService : IAgentService
{
  private readonly AgentRunner _runner;
  private readonly IAgentHistoryStore _history;

  public PersistedAgentService(
      AgentRunner runner,
      IAgentHistoryStore history)
  {
    _runner = runner;
    _history = history;
  }


  public async Task<AgentRunResult> RunAsync(
      AgentRequest request,
      IAgentInteraction interaction,
      CancellationToken cancellationToken = default)
  {
    AgentRequest effectiveRequest;

    if (request.SessionId is Guid sessionId)
    {
      AgentSessionContext context =
          await _history.LoadSessionContextAsync(
              sessionId,
              cancellationToken);

      effectiveRequest = request with
      {
        System = context.System,
        OriginalTask = context.OriginalTask,
        Conversation = context.Conversation,
        History = context.RecentSteps
      };
    }
    else
    {
      effectiveRequest = request with
      {
        OriginalTask = request.UserTask,
        Conversation = Array.Empty<AgentConversationMessage>(),
        History = Array.Empty<AgentStep>()
      };
    }

    AgentHistoryRunIds ids =
        await _history.BeginRunAsync(
            effectiveRequest,
            cancellationToken);

    var persistentInteraction = new PersistingInteraction(
        interaction,
        _history,
        ids.RunId);

    try
    {
      AgentRunResult result = await _runner.RunAsync(
          effectiveRequest,
          persistentInteraction,
          cancellationToken);

      await _history.CompleteRunAsync(
          ids.RunId,
          result.Status.ToString(),
          result.Message,
          CancellationToken.None);

      return result with
      {
        SessionId = ids.SessionId
      };
    }
    catch (OperationCanceledException)
        when (cancellationToken.IsCancellationRequested)
    {
      await _history.CompleteRunAsync(
          ids.RunId,
          "Cancelled",
          "Виконання скасовано користувачем.",
          CancellationToken.None);

      throw;
    }
    catch (Exception ex)
    {
      try
      {
        await _history.CompleteRunAsync(
            ids.RunId,
            "Faulted",
            $"Помилка: {ex.Message}",
            CancellationToken.None);
      }
      catch
      {
      }

      throw;
    }
  }

  private sealed class PersistingInteraction : IAgentInteraction
  {
    private readonly IAgentInteraction _inner;
    private readonly IAgentHistoryStore _history;
    private readonly Guid _runId;

    private int _stepNumber;

    public PersistingInteraction(
        IAgentInteraction inner,
        IAgentHistoryStore history,
        Guid runId)
    {
      _inner = inner;
      _history = history;
      _runId = runId;
    }

    public async Task ReportAsync(
        AgentProgress progress,
        CancellationToken cancellationToken)
    {
      _stepNumber = progress.StepNumber;

      await _history.AppendProgressAsync(
          _runId,
          progress,
          cancellationToken);

      await _inner.ReportAsync(
          progress,
          cancellationToken);
    }

    public async Task<bool> ConfirmCommandAsync(
        AgentDecision decision,
        CommandReview review,
        RiskAssessment? assessment,
        CancellationToken cancellationToken)
    {
      await _history.AppendApprovalAsync(
          _runId,
          _stepNumber,
          decision,
          review,
          assessment,
          null,
          cancellationToken);

      bool approved = await _inner.ConfirmCommandAsync(
          decision,
          review,
          assessment,
          cancellationToken);

      await _history.AppendApprovalAsync(
          _runId,
          _stepNumber,
          decision,
          review,
          assessment,
          approved,
          CancellationToken.None);

      return approved;
    }
  }
}
