
namespace SmartAgent.Core.Execution;

public sealed record ShellCommand(
    string Text,
    string? WorkingDirectory = null,
    TimeSpan? Timeout = null
);
