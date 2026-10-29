
namespace SmartAgent.Core.Execution;

public sealed record CommandExecutionResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    TimeSpan Duration,
    bool TimedOut,
    bool OutputTruncated,
    bool ErrorTruncated
)
{
  public bool IsSuccessful => ExitCode == 0 && !TimedOut;
}
