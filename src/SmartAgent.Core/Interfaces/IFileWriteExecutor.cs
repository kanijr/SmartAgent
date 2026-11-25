using SmartAgent.Core.Agent;

namespace SmartAgent.Core.Interfaces;

public interface IFileWriteExecutor
{
  Task<AgentToolResult> ExecuteAsync(
      IReadOnlyList<AgentWriteEntry> entries,
      string workingDirectory,
      CancellationToken cancellationToken = default);
}
