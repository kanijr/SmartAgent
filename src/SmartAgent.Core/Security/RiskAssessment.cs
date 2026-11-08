
namespace SmartAgent.Core.Security;

public enum RiskVerdict
{
  ProceedToApproval,
  Block,
  AskUser
}

public enum RiskSeverity
{
  Low,
  Medium,
  High,
  Critical
}

public sealed record RiskAssessment(
    RiskVerdict Verdict,
    RiskSeverity Severity,
    bool IsRelevant,
    string Impact,
    string Reason
);
