
namespace SmartAgent.Core.Security;

public enum CommandPermission
{
  AutoAllow,
  RequireApproval,
  Deny
}

[Flags]
public enum CommandSignal
{
  None = 0,
  FileDeletion = 1 << 0,
  NetworkAccess = 1 << 1,
  PackageInstallation = 1 << 2,
  DynamicExecution = 1 << 3,
  PrivilegeChange = 1 << 4,
  GitModification = 1 << 5,
  BuildExecution = 1 << 6,
  SystemModification = 1 << 7
}

public sealed record CommandReview(
    CommandPermission Permission,
    CommandSignal Signals,
    string? DenialReason = null
);
