
using System.Diagnostics;
using System.Security;
using System.Text;
using SmartAgent.Core.Agent;
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Infrastructure.Tools;

public sealed class FileWriteExecutor : IFileWriteExecutor
{
  private const int MaxEntries = 12;
  private const int MaxFileBytes = 32 * 1024;
  private const int MaxBatchBytes = 64 * 1024;

  public async Task<AgentToolResult> ExecuteAsync(
      IReadOnlyList<AgentWriteEntry> entries,
      string workingDirectory,
      CancellationToken cancellationToken = default)
  {
    var stopwatch = Stopwatch.StartNew();
    var output = new List<string>();

    try
    {
      var plans = Validate(entries, workingDirectory);

      foreach (var plan in plans)
      {
        cancellationToken.ThrowIfCancellationRequested();

        var entry = plan.Entry;

        string path = ScopedToolPath.Resolve(
            entry.Path, workingDirectory);

        if (entry.Kind == "directory")
        {
          bool dirExisted = Directory.Exists(path);

          Directory.CreateDirectory(path);

          output.Add(
              $"{(dirExisted ? "Exists" : "Created")} DIR: " +
              entry.Path);

          continue;
        }

        string parent = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(parent);

        path = ScopedToolPath.Resolve(
            entry.Path, workingDirectory);

        if (Directory.Exists(path))
          throw new IOException(
              $"Шлях є каталогом: {entry.Path}");

        bool existed = File.Exists(path);

        if (existed && !entry.Overwrite)
        {
          throw new IOException(
              $"Файл уже існує: {entry.Path}. " +
              "Для заміни потрібен overwrite=true.");
        }

        string temporary = Path.Combine(
            parent,
            $".smartagent-{Guid.NewGuid():N}.tmp");

        try
        {
          await File.WriteAllTextAsync(
              temporary,
              entry.Content,
              new UTF8Encoding(false),
              cancellationToken);

          cancellationToken.ThrowIfCancellationRequested();

          File.Move(
              temporary,
              path,
              overwrite: entry.Overwrite);
        }
        finally
        {
          if (File.Exists(temporary))
            File.Delete(temporary);
        }

        output.Add(
            $"{(existed ? "Updated" : "Created")} FILE: " +
            $"{entry.Path} ({plan.Bytes} bytes)");
      }

      return new AgentToolResult(
          true,
          string.Join("\n", output),
          "",
          stopwatch.Elapsed);
    }
    catch (OperationCanceledException)
        when (cancellationToken.IsCancellationRequested)
    {
      return new AgentToolResult(
          false,
          string.Join("\n", output),
          "Пакетний запис скасовано. " +
          "Деякі попередні операції могли завершитися.",
          stopwatch.Elapsed);
    }
    catch (Exception ex) when (
        ex is IOException or
        UnauthorizedAccessException or
        ArgumentException or
        SecurityException or
        NotSupportedException)
    {
      return new AgentToolResult(
          false,
          string.Join("\n", output),
          $"Запис зупинено: {ex.Message}",
          stopwatch.Elapsed);
    }
  }

  private static List<(AgentWriteEntry Entry, int Bytes)> Validate(
      IReadOnlyList<AgentWriteEntry> entries,
      string workingDirectory)
  {
    if (entries is null ||
        entries.Count == 0 ||
        entries.Count > MaxEntries)
    {
      throw new ArgumentException(
          $"Кількість елементів має бути від 1 до {MaxEntries}.");
    }

    var comparison = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    var paths = new HashSet<string>(comparison);
    var plans = new List<(AgentWriteEntry Entry, int Bytes)>();

    int totalBytes = 0;

    foreach (var entry in entries)
    {
      if (entry is null)
        throw new ArgumentException("Некоректний елемент пакета.");

      if (entry.Kind is not ("file" or "directory"))
        throw new ArgumentException(
            $"Невідомий тип елемента: {entry.Kind}");

      if (string.IsNullOrWhiteSpace(entry.Path))
        throw new ArgumentException("Порожній шлях.");

      string fullPath = ScopedToolPath.Resolve(
          entry.Path, workingDirectory);

      if (!paths.Add(fullPath))
        throw new ArgumentException(
            $"Повторення шляху: {entry.Path}");

      if (entry.Kind == "directory")
      {
        if (!string.IsNullOrEmpty(entry.Content))
          throw new ArgumentException(
              "Каталог не може містити content.");

        if (File.Exists(fullPath))
          throw new IOException(
              $"На місці каталогу є файл: {entry.Path}");

        plans.Add((entry, 0));
        continue;
      }

      if (Directory.Exists(fullPath))
        throw new IOException(
            $"На місці файлу є каталог: {entry.Path}");

      if (File.Exists(fullPath) && !entry.Overwrite)
      {
        throw new IOException(
            $"Файл уже існує: {entry.Path}. " +
            "Потрібен overwrite=true.");
      }

      int bytes = Encoding.UTF8.GetByteCount(
          entry.Content);

      if (bytes > MaxFileBytes)
        throw new ArgumentException(
            $"Файл завеликий: {entry.Path}");

      totalBytes += bytes;

      if (totalBytes > MaxBatchBytes)
        throw new ArgumentException(
            "Загальний розмір пакета перевищує ліміт.");

      plans.Add((entry, bytes));
    }

    // Не можна одночасно створювати файл і
    // вкладені елементи всередині цього файлу.
    var files = plans
        .Where(p => p.Entry.Kind == "file")
        .Select(p => ScopedToolPath.Resolve(
            p.Entry.Path, workingDirectory))
        .ToArray();

    foreach (string file in files)
    {
      foreach (string other in paths)
      {
        if (other.StartsWith(
            file + Path.DirectorySeparatorChar,
            OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal))
        {
          throw new ArgumentException(
              "Пакет містить несумісні шляхи.");
        }
      }
    }

    return plans;
  }
}
