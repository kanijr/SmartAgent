
using System.Diagnostics;
using System.Security;
using System.Text;
using SmartAgent.Core.Agent;
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Infrastructure.Tools;

public sealed class ReadOnlyToolExecutor
    : IReadOnlyToolExecutor
{
  private const int MaxEntries = 40;
  private const int MaxReadBytes = 32 * 1024;

  public async Task<AgentToolResult> ExecuteAsync(
      AgentActionType type,
      string path,
      string workingDirectory,
      CancellationToken cancellationToken = default)
  {
    cancellationToken.ThrowIfCancellationRequested();

    var stopwatch = Stopwatch.StartNew();
    try
    {
      string fullPath = ScopedToolPath.Resolve(
          string.IsNullOrWhiteSpace(path) ? "." : path,
          workingDirectory);


      AgentToolResult result = type switch
      {
        AgentActionType.InspectDirectory =>
            InspectDirectory(fullPath, stopwatch),

        AgentActionType.FileExists =>
            CheckExists(fullPath, stopwatch),

        AgentActionType.ReadFile =>
            await ReadFileAsync(
                fullPath, cancellationToken, stopwatch),

        _ => throw new ArgumentException(
            "Unsupported tool type.")
      };

      stopwatch.Stop();
      return result;
    }
    catch (Exception ex) when (
        ex is IOException or
        UnauthorizedAccessException or
        ArgumentException or
        NotSupportedException or
        SecurityException)
    {
      return new AgentToolResult(
          false, "", ex.Message, stopwatch.Elapsed);
    }
  }

  private static AgentToolResult InspectDirectory(
      string path,
      Stopwatch stopwatch)
  {
    if (!Directory.Exists(path))
      return new(false, "", "Каталог не існує.", stopwatch.Elapsed);

    var entries = Directory
        .EnumerateFileSystemEntries(path)
        .Take(MaxEntries + 1)
        .ToArray();

    bool truncated = entries.Length > MaxEntries;

    var lines = entries
        .Take(MaxEntries)
        .Select(entry =>
        {
          var attributes = File.GetAttributes(entry);

          string kind =
                  attributes.HasFlag(FileAttributes.ReparsePoint)
                      ? "LINK"
                      : attributes.HasFlag(FileAttributes.Directory)
                          ? "DIR"
                          : "FILE";

          return $"{kind}: {Path.GetFileName(entry)}";
        })
        .OrderBy(x => x, StringComparer.OrdinalIgnoreCase);

    string output = string.Join("\n", lines);

    if (truncated)
      output += "\n[More entries omitted]";

    if (output.Length == 0)
      output = "[Empty directory]";

    return new(true, output, "", stopwatch.Elapsed, truncated);
  }

  private static AgentToolResult CheckExists(
      string path,
      Stopwatch stopwatch)
  {
    bool isFile = File.Exists(path);
    bool isDirectory = Directory.Exists(path);

    string output = isFile
        ? "Exists: file"
        : isDirectory
            ? "Exists: directory"
            : "Does not exist";

    return new(true, output, "", stopwatch.Elapsed);
  }

  private static async Task<AgentToolResult> ReadFileAsync(
      string path,
      CancellationToken cancellationToken,
      Stopwatch stopwatch)
  {
    if (!File.Exists(path))
      return new(false, "", "Файл не існує.", stopwatch.Elapsed);

    await using var stream = new FileStream(
        path,
        FileMode.Open,
        FileAccess.Read,
        FileShare.ReadWrite,
        bufferSize: 4096,
        options: FileOptions.Asynchronous |
                 FileOptions.SequentialScan);

    byte[] buffer = new byte[MaxReadBytes + 1];
    int total = 0;

    while (total < buffer.Length)
    {
      int count = await stream.ReadAsync(
          buffer.AsMemory(total),
          cancellationToken);

      if (count == 0)
        break;

      total += count;
    }

    bool truncated = total > MaxReadBytes;
    int length = Math.Min(total, MaxReadBytes);

    string content = Encoding.UTF8.GetString(
        buffer.AsSpan(0, length));

    if (truncated)
      content += "\n[File content truncated]";

    return new(true, content, "", stopwatch.Elapsed, truncated);
  }
}
