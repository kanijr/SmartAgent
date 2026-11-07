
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


  private static readonly Regex RiskIndicators = new(
      @"\b(Remove-Item|Clear-Content|Format-Volume|" +
      @"Stop-Computer|Restart-Computer|Set-MpPreference|" +
      @"sudo|rm|mkfs|dd|curl|wget|Invoke-Expression|" +
      @"Invoke-WebRequest|Invoke-RestMethod|" +
      @"git\s+push|git\s+reset|npm\s+install|" +
      @"pip\s+install|dotnet\s+build)\b",
      RegexOptions.IgnoreCase |
      RegexOptions.CultureInvariant |
      RegexOptions.Compiled,
      TimeSpan.FromMilliseconds(100));

  public CommandReview Evaluate(ShellCommand command)
  {
    if (string.IsNullOrWhiteSpace(command.Text))
    {
      return Deny("Порожня команда.");
    }

    if (command.Text.Length > MaxCommandLength)
    {
      return Deny(
          "Команда перевищує дозволений розмір.");
    }

    if (command.Text.Any(c =>
        char.IsControl(c) &&
        c != '\r' &&
        c != '\n' &&
        c != '\t'))
    {
      return Deny(
          "Команда містить недопустимі керівні символи.");
    }

    if (string.IsNullOrWhiteSpace(command.WorkingDirectory) ||
        !Directory.Exists(command.WorkingDirectory))
    {
      return Deny(
          "Робочий каталог не існує.");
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
          CommandRisk.Low,
          "Команда входить до точного списку " +
          "автоматично дозволених операцій.");
    }

    bool elevatedRisk = RiskIndicators.IsMatch(text);

    return new CommandReview(
        CommandPermission.RequireApproval,
        elevatedRisk
            ? CommandRisk.Elevated
            : CommandRisk.Unknown,
        elevatedRisk
            ? "Команда може виконувати системні зміни, " +
              "запускати код або звертатися до мережі. " +
              "Необхідна перевірка користувачем."
            : "Це довільна Shell-команда. Її безпечність " +
              "не підтверджена, тому потрібен дозвіл.");
  }

  private static CommandReview Deny(string reason)
  {
    return new CommandReview(
        CommandPermission.Deny,
        CommandRisk.Elevated,
        reason);
  }
}
