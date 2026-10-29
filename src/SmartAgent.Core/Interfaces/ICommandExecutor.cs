using SmartAgent.Core.Execution;

namespace SmartAgent.Core.Interfaces;

public interface ICommandExecutor
{
  Task<CommandExecutionResult> ExecuteAsync(
      ShellCommand command,
      CancellationToken cancellationToken = default
  );
}
