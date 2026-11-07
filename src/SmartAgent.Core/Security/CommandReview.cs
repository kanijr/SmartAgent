
namespace SmartAgent.Core.Security;

public enum CommandPermission
{
  AutoAllow,
  RequireApproval,
  Deny
}

public enum CommandRisk
{
  Low,
  Unknown,
  Elevated
}

public sealed record CommandReview(
    CommandPermission Permission,
    CommandRisk Risk,
    string Reason
);
