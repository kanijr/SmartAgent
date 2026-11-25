
using SmartAgent.Core.History;
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Core.Services;

public sealed class AgentSessionService : IAgentSessionService
{
  private readonly IAgentHistoryStore _history;

  public AgentSessionService(IAgentHistoryStore history)
  {
    _history = history;
  }

  public Task<IReadOnlyList<AgentSessionSummary>> GetSessionsAsync(
      CancellationToken cancellationToken = default)
  {
    return _history.GetSessionsAsync(
        cancellationToken: cancellationToken);
  }

  public Task<IReadOnlyList<AgentHistoryEvent>> GetEventsAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default)
  {
    return _history.GetEventsAsync(
        sessionId, cancellationToken);
  }


  public Task<IReadOnlyList<AgentHistoryRun>> GetRunsAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default)
  {
    return _history.GetRunsAsync(sessionId, cancellationToken);
  }

  public Task DeleteSessionAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default)
  {
    return _history.DeleteSessionAsync(
        sessionId,
        cancellationToken);
  }
}
