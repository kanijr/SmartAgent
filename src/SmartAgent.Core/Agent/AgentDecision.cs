
namespace SmartAgent.Core.Agent;

public enum AgentActionType
{
  ExecuteCommand,
  AskUser,
  Finish
}

public sealed record AgentDecision(
    AgentActionType Type,
    string Command,
    string Explanation,
    string Message
);
