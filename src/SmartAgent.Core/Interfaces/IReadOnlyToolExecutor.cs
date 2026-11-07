
using SmartAgent.Core.Agent;

namespace SmartAgent.Core.Interfaces;

public interface IReadOnlyToolExecutor
{
  Task<AgentToolResult> ExecuteAsync(
      AgentActionType type,
      string path,
      string workingDirectory,
      CancellationToken cancellationToken = default);
}
