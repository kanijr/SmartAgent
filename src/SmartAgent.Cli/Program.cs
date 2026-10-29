
using System.Text;
using SmartAgent.Core.Execution;
using SmartAgent.Core.Interfaces;
using SmartAgent.Infrastructure.Shell;

Console.InputEncoding = OperatingSystem.IsWindows()
    ? Encoding.Unicode
    : new UTF8Encoding(false);

Console.OutputEncoding = new UTF8Encoding(false);

ICommandExecutor executor = new ProcessCommandExecutor();

string workingDirectory = Environment.CurrentDirectory;

string shellName = OperatingSystem.IsWindows()
    ? "PowerShell"
    : "Bash";

Console.WriteLine("SmartAgent CLI");
Console.WriteLine($"Shell: {shellName}");
Console.WriteLine("Commands: :exit, :cd <path>");
Console.WriteLine();

while (true)
{
  Console.Write($"{workingDirectory}> ");

  string? input = Console.ReadLine();

  if (input is null ||
      input.Trim().Equals(":exit", StringComparison.OrdinalIgnoreCase))
  {
    break;
  }
  if (string.IsNullOrWhiteSpace(input))
    continue;

  if (input.StartsWith(":cd ", StringComparison.OrdinalIgnoreCase))
  {
    string path = input[4..].Trim().Trim('"');

    try
    {
      string newDirectory = Path.GetFullPath(
          path, workingDirectory);

      if (Directory.Exists(newDirectory))
      {
        workingDirectory = newDirectory;
      }
      else
      {
        Console.WriteLine("Directory does not exist.");
      }
    }
    catch (Exception ex)
    {
      Console.WriteLine($"Error: {ex.Message}");
    }

    continue;
  }

  var command = new ShellCommand(
      Text: input,
      WorkingDirectory: workingDirectory
  );

  try
  {
    var result = await executor.ExecuteAsync(command);

    if (!string.IsNullOrWhiteSpace(result.StandardOutput))
    {
      Console.WriteLine(result.StandardOutput);
    }

    if (!string.IsNullOrWhiteSpace(result.StandardError))
    {
      Console.Error.WriteLine(result.StandardError);
    }

    if (result.OutputTruncated || result.ErrorTruncated)
    {
      Console.WriteLine("[Output was truncated]");
    }

    if (result.TimedOut)
    {
      Console.WriteLine("[Command timed out]");
    }

    Console.WriteLine(
        $"Exit code: {result.ExitCode} | " +
        $"Duration: {result.Duration.TotalMilliseconds:F0} ms");
  }
  catch (Exception ex)
  {
    Console.WriteLine($"Execution error: {ex.Message}");
  }

  Console.WriteLine();
}

Console.WriteLine("SmartAgent stopped.");
