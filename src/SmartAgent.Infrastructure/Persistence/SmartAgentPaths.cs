
namespace SmartAgent.Infrastructure.Persistence;

public static class SmartAgentPaths
{
  public static string DataDirectory
  {
    get
    {
      if (OperatingSystem.IsWindows())
      {
        return Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "SmartAgent");
      }

      string? xdg = Environment.GetEnvironmentVariable(
          "XDG_DATA_HOME");

      string root = !string.IsNullOrWhiteSpace(xdg)
                    && Path.IsPathFullyQualified(xdg)
          ? xdg
          : Path.Combine(
              Environment.GetFolderPath(
                  Environment.SpecialFolder.UserProfile),
              ".local", "share");

      return Path.Combine(root, "SmartAgent");
    }
  }

  public static string DatabasePath =>
      Path.Combine(DataDirectory, "smartagent.db");

  public static void EnsureDataDirectory()
  {
    Directory.CreateDirectory(DataDirectory);

    if (OperatingSystem.IsLinux())
    {
      File.SetUnixFileMode(
          DataDirectory,
          UnixFileMode.UserRead |
          UnixFileMode.UserWrite |
          UnixFileMode.UserExecute);
    }
  }
}
