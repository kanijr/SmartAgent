
namespace SmartAgent.Core.Agent;

public sealed record SystemContext(
    string OperatingSystem,
    string Shell,
    string WorkingDirectory
)
{
  public static SystemContext Detect(string workingDirectory)
  {
    if (OperatingSystemIsWindows())
    {
      return new SystemContext(
          "Windows",
          "Windows PowerShell 5.1",
          Path.GetFullPath(workingDirectory));
    }

    if (OperatingSystemIsLinux())
    {
      return new SystemContext(
          "Linux",
          "Bash",
          Path.GetFullPath(workingDirectory));
    }

    throw new PlatformNotSupportedException();
  }

  private static bool OperatingSystemIsWindows() =>
      System.OperatingSystem.IsWindows();

  private static bool OperatingSystemIsLinux() =>
      System.OperatingSystem.IsLinux();
}
