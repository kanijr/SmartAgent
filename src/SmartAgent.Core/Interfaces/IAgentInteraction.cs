using SmartAgent.Core.Agent;

namespace SmartAgent.Core.Interfaces;

public interface IAgentInteraction
{
  Task<bool> ConfirmCommandAsync(
      AgentDecision decision,
      CancellationToken cancellationToken);

  Task ReportAsync(
      AgentProgress progress,
      CancellationToken cancellationToken);
}
