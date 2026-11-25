
namespace SmartAgent.Infrastructure.Tools;

internal static class ScopedToolPath
{
  public static string Resolve(
      string requestedPath,
      string workingDirectory)
  {
    if (string.IsNullOrWhiteSpace(workingDirectory) ||
        !Directory.Exists(workingDirectory))
    {
      throw new DirectoryNotFoundException(
          "Робочий каталог не існує.");
    }

    if (string.IsNullOrWhiteSpace(requestedPath))
      throw new ArgumentException("Шлях не задано.");

    if (Path.IsPathRooted(requestedPath))
      throw new UnauthorizedAccessException(
          "Для інструмента потрібен відносний шлях.");

    string root = Path.TrimEndingDirectorySeparator(
        Path.GetFullPath(workingDirectory));

    string fullPath = Path.GetFullPath(
        requestedPath, root);

    string relative = Path.GetRelativePath(
        root, fullPath);

    if (relative == ".." ||
        relative.StartsWith(
            ".." + Path.DirectorySeparatorChar,
            StringComparison.Ordinal) ||
        Path.IsPathRooted(relative))
    {
      throw new UnauthorizedAccessException(
          "Шлях виходить за межі робочого каталогу.");
    }

    CheckNoLink(root);

    string current = root;

    if (relative != ".")
    {
      string[] segments = relative.Split(
          Path.DirectorySeparatorChar,
          StringSplitOptions.RemoveEmptyEntries);

      foreach (string segment in segments)
      {
        if (IsSensitiveName(segment))
          throw new UnauthorizedAccessException(
              $"Доступ до шляху заборонено: {segment}");

        current = Path.Combine(current, segment);
        CheckNoLink(current);
      }
    }

    return fullPath;
  }

  private static void CheckNoLink(string path)
  {
    try
    {
      var attributes = File.GetAttributes(path);

      if (attributes.HasFlag(FileAttributes.ReparsePoint))
      {
        throw new UnauthorizedAccessException(
            "Символічні посилання та reparse points заборонені.");
      }
    }
    catch (FileNotFoundException)
    {
      // Компонент шляху ще не створений.
    }
    catch (DirectoryNotFoundException)
    {
      // Батьківський каталог ще не створений.
    }
  }

  private static bool IsSensitiveName(string name)
  {
    string value = name.ToLowerInvariant();

    return value is ".git" or ".ssh" or ".aws" or
           "id_rsa" or "id_ed25519"
        || value.StartsWith(".env", StringComparison.Ordinal)
        || value.Contains("secret", StringComparison.Ordinal)
        || value.Contains("credential", StringComparison.Ordinal)
        || value.EndsWith(".pem", StringComparison.Ordinal)
        || value.EndsWith(".pfx", StringComparison.Ordinal)
        || value.EndsWith(".key", StringComparison.Ordinal);
  }
}
