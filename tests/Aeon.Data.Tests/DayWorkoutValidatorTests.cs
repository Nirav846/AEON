using System.Diagnostics;
using Xunit;

namespace Aeon.Data.Tests;

public class DayWorkoutValidatorTests
{
    private const string ValidCourtRecord =
        """{"id":999,"name":"Court: Validator Fixture","muscle_group":"Court","sports":["Tennis"],"blocks":[{"type":"Power","exercises":[{"name":"Lateral Bound","rx":"4 x 3","sport_notes":{"Tennis":"Long bound"}}]}],"status":"approved"}""";

    [Fact]
    public void Validator_AcceptsValidCourtRecord()
    {
        var result = RunValidator(ValidCourtRecord);
        Assert.True(result.ExitCode == 0, result.Output);
    }

    [Fact]
    public void Validator_RejectsSportNotesKeyNotInSports()
    {
        var bad = ValidCourtRecord.Replace("\"Tennis\":\"Long bound\"", "\"Pickleball\":\"Short bound\"");
        var result = RunValidator(bad);
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("sport_notes key", result.Output);
    }

    [Fact]
    public void Validator_RejectsCourtRecordWithoutSports()
    {
        var bad = ValidCourtRecord.Replace(",\"sports\":[\"Tennis\"]", "");
        var result = RunValidator(bad);
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("must have a non-empty sports array", result.Output);
    }

    private static (int ExitCode, string Output) RunValidator(string recordJson)
    {
        var root = FindRepoRoot();
        var tempDir = Path.Combine(Path.GetTempPath(), "aeon-day-workout-validator-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var tempFile = Path.Combine(tempDir, "day_workouts.jsonl");
            File.WriteAllText(tempFile, recordJson + "\n");

            var psi = new ProcessStartInfo("python")
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            psi.ArgumentList.Add(Path.Combine("scripts", "validate.py"));
            psi.ArgumentList.Add("--require-jsonschema");
            psi.ArgumentList.Add(tempFile);

            using var proc = Process.Start(psi)!;
            var stdout = proc.StandardOutput.ReadToEnd();
            var stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            return (proc.ExitCode, stdout + stderr);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException();
    }
}
