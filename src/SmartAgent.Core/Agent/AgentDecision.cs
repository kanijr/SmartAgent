
namespace SmartAgent.Core.Agent;

public enum AgentActionType
{
  ExecuteCommand,
  InspectDirectory,
  FileExists,
  ReadFile,
  AskUser,
  Finish,
  WriteFiles
}

public sealed record AgentDecision(
    AgentActionType Type,
    string Command,
    string Explanation,
    string Message,
    string Path = "",
    IReadOnlyList<AgentWriteEntry>? Entries = null,
    string TaskState = ""
);
