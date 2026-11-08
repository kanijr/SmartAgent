
using SmartAgent.Core.Agent;
using SmartAgent.Core.Security;

namespace SmartAgent.Core.Interfaces;

public interface IAgentRiskAnalyzer
{
  Task<RiskAssessment> AnalyzeAsync(
      AgentRequest request,
      AgentDecision decision,
      CommandReview policyReview,
      CancellationToken cancellationToken = default);
}
