
using System.Diagnostics;
using System.Text;
using SmartAgent.Core.Execution;
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Infrastructure.Shell;

public sealed class ProcessCommandExecutor : ICommandExecutor
{
  private const int OutputLimit = 16_000;

  private static readonly TimeSpan DefaultTimeout =
      TimeSpan.FromSeconds(360);

  public async Task<CommandExecutionResult> ExecuteAsync(
        ShellCommand command,
        CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(command.Text))
      throw new ArgumentException("Command cannot be empty.");

    string shell;
    string commandArgument;
    string finalCommandText = command.Text;

    if (OperatingSystem.IsWindows())
    {
      shell = "powershell.exe";
      commandArgument = "-Command";

      finalCommandText = $"[Console]::InputEncoding = [System.Text.Encoding]::UTF8; " +
                          "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " +
                          "$PSDefaultParameterValues = @{" +
                            "'Get-Content:Encoding'='utf8';" +
                            "'Out-File:Encoding'='utf8';" +
                            "'Set-Content:Encoding'='utf8';" +
                            "'Export-Csv:Encoding'='utf8';" +
                            "'Import-Csv:Encoding'='utf8'" +
                          "}; " +
                          command.Text;
    }
    else if (OperatingSystem.IsLinux())
    {
      shell = "/bin/bash";
      commandArgument = "-c";
    }
    else
    {
      throw new PlatformNotSupportedException(
          "Only Windows and Linux are supported.");
    }

    var startInfo = new ProcessStartInfo
    {
      FileName = shell,
      WorkingDirectory = command.WorkingDirectory
            ?? Environment.CurrentDirectory,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
      CreateNoWindow = true,

      StandardOutputEncoding = Encoding.UTF8,
      StandardErrorEncoding = Encoding.UTF8
    };

    if (OperatingSystem.IsWindows())
    {
      startInfo.ArgumentList.Add("-NoProfile");
      startInfo.ArgumentList.Add("-NonInteractive");
    }

    startInfo.ArgumentList.Add(commandArgument);
    startInfo.ArgumentList.Add(finalCommandText);

    using var process = new Process { StartInfo = startInfo };

    using var timeoutSource =
        CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);

    timeoutSource.CancelAfter(command.Timeout ?? DefaultTimeout);

    var stopwatch = Stopwatch.StartNew();

    if (!process.Start())
      throw new InvalidOperationException(
          "Failed to start the shell process.");

    var outputTask = ReadLimitedAsync(process.StandardOutput);
    var errorTask = ReadLimitedAsync(process.StandardError);

    bool timedOut = false;

    try
    {
      await process.WaitForExitAsync(timeoutSource.Token);
    }
    catch (OperationCanceledException)
    {
      timedOut = !cancellationToken.IsCancellationRequested;

      try
      {
        if (!process.HasExited)
          process.Kill(entireProcessTree: true);
      }
      catch (InvalidOperationException)
      {
        // The process has already exited.
      }

      await process.WaitForExitAsync();

      if (!timedOut)
        cancellationToken.ThrowIfCancellationRequested();
    }

    var (output, outputTruncated) = await outputTask;
    var (error, errorTruncated) = await errorTask;

    stopwatch.Stop();

    return new CommandExecutionResult(
        ExitCode: process.ExitCode,
        StandardOutput: output,
        StandardError: error,
        Duration: stopwatch.Elapsed,
        TimedOut: timedOut,
        OutputTruncated: outputTruncated,
        ErrorTruncated: errorTruncated
    );
  }

  private static async Task<(string Text, bool Truncated)>
      ReadLimitedAsync(StreamReader reader)
  {
    var builder = new StringBuilder();
    var buffer = new char[4096];
    bool truncated = false;

    int read;

    while ((read = await reader.ReadAsync(buffer.AsMemory())) > 0)
    {
      int remaining = OutputLimit - builder.Length;
      int count = Math.Min(read, remaining);

      if (count > 0)
        builder.Append(buffer, 0, count);

      if (count < read)
        truncated = true;
    }

    return (builder.ToString(), truncated);
  }
}
