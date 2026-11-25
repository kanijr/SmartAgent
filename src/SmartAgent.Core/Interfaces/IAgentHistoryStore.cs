
using SmartAgent.Core.Agent;
using SmartAgent.Core.History;
using SmartAgent.Core.Security;

namespace SmartAgent.Core.Interfaces;

public interface IAgentHistoryStore
{
  Task<AgentHistoryRunIds> BeginRunAsync(
      AgentRequest request,
      CancellationToken cancellationToken = default);
  Task<IReadOnlyList<AgentHistoryRun>> GetRunsAsync(
    Guid sessionId,
    CancellationToken cancellationToken = default);
  Task AppendProgressAsync(
      Guid runId,
      AgentProgress progress,
      CancellationToken cancellationToken = default);

  Task AppendApprovalAsync(
      Guid runId,
      int stepNumber,
      AgentDecision decision,
      CommandReview review,
      RiskAssessment? assessment,
      bool? approved,
      CancellationToken cancellationToken = default);

  Task CompleteRunAsync(
      Guid runId,
      string status,
      string? summary,
      CancellationToken cancellationToken = default);

  Task DeleteSessionAsync(
    Guid sessionId,
    CancellationToken cancellationToken = default);

  Task<AgentSessionContext> LoadSessionContextAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default);

  Task<IReadOnlyList<AgentSessionSummary>> GetSessionsAsync(
      int limit = 100,
      CancellationToken cancellationToken = default);

  Task<IReadOnlyList<AgentHistoryEvent>> GetEventsAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default);
}
