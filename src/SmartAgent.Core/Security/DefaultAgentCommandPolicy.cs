
using System.Text.RegularExpressions;
using SmartAgent.Core.Execution;
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Core.Security;

public sealed class DefaultAgentCommandPolicy
    : IAgentCommandPolicy
{
  private const int MaxCommandLength = 8192;

  private static readonly HashSet<string> WindowsAutoCommands =
      new(StringComparer.Ordinal)
      {
            "Get-Date",
            "Get-Location"
      };

  private static readonly HashSet<string> LinuxAutoCommands =
      new(StringComparer.Ordinal)
      {
            "pwd"
      };

  private static readonly (
      CommandSignal Signal,
      Regex Pattern)[] Indicators =
  [
      (
            CommandSignal.FileDeletion,
            CreateRegex(@"\b(Remove-Item|Clear-Content|Format-Volume|rm|mkfs|dd)\b")
        ),
        (
            CommandSignal.NetworkAccess,
            CreateRegex(@"\b(?:curl|wget|Invoke-WebRequest|Invoke-RestMethod)\b")
        ),
        (
            CommandSignal.PackageInstallation,
            CreateRegex(@"\b(?:npm\s+install|pip\s+install)\b")
        ),
        (
            CommandSignal.DynamicExecution,
            CreateRegex(@"\b(Invoke-Expression|iex)\b")
        ),
        (
            CommandSignal.PrivilegeChange,
            CreateRegex(@"\bsudo\b")
        ),
        (
            CommandSignal.GitModification,
            CreateRegex(@"\bgit\s+(?:push|reset)\b")
        ),
        (
            CommandSignal.BuildExecution,
            CreateRegex(@"\bdotnet\s+build\b")
        ),
        (
            CommandSignal.SystemModification,
            CreateRegex(
                @"\b(?:Format-Volume|Stop-Computer|Restart-Computer|Set-MpPreference|mkfs|dd)\b")
        )
  ];

  public CommandReview Evaluate(ShellCommand command)
  {
    if (string.IsNullOrWhiteSpace(command.Text))
      return Deny("Порожня команда.");

    if (command.Text.Length > MaxCommandLength)
      return Deny("Команда перевищує дозволений розмір.");

    if (command.Text.Any(c =>
        char.IsControl(c) &&
        c != '\r' &&
        c != '\n' &&
        c != '\t'))
    {
      return Deny("Команда містить недопустимі керівні символи.");
    }

    if (string.IsNullOrWhiteSpace(command.WorkingDirectory) ||
        !Directory.Exists(command.WorkingDirectory))
    {
      return Deny("Робочий каталог не існує.");
    }

    string text = command.Text.Trim();

    bool autoAllowed = OperatingSystem.IsWindows()
        ? WindowsAutoCommands.Contains(text)
        : OperatingSystem.IsLinux() &&
          LinuxAutoCommands.Contains(text);

    if (autoAllowed)
    {
      return new CommandReview(
          CommandPermission.AutoAllow,
          CommandSignal.None);
    }

    CommandSignal signals = CommandSignal.None;

    foreach (var (signal, pattern) in Indicators)
    {
      try
      {
        if (pattern.IsMatch(text))
          signals |= signal;
      }
      catch (RegexMatchTimeoutException)
      {
        signals |= signal;
      }
    }

    return new CommandReview(
        CommandPermission.RequireApproval,
        signals);
  }

  private static CommandReview Deny(string reason)
  {
    return new CommandReview(
        CommandPermission.Deny,
        CommandSignal.None,
        reason);
  }

  private static Regex CreateRegex(string pattern)
  {
    return new Regex(
        pattern,
        RegexOptions.IgnoreCase |
        RegexOptions.CultureInvariant |
        RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(100));
  }
}
