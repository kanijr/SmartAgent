using SmartAgent.Core.Agent;
using SmartAgent.Core.Security;

namespace SmartAgent.Core.Interfaces;

public interface IAgentInteraction
{
  Task<bool> ConfirmCommandAsync(
      AgentDecision decision,
      CommandReview review,
      CancellationToken cancellationToken);

  Task ReportAsync(
      AgentProgress progress,
      CancellationToken cancellationToken);
}
