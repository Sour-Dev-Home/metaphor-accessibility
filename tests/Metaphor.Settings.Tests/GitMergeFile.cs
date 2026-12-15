using System.Diagnostics;
using System.Text;

namespace Metaphor.Settings.Tests;

/// <summary>Git's own three-way text merge (<c>git merge-file</c>), the line merge a merge queue makes, so a test can
/// show two branches' regenerated pages merge without a conflict (#1953). Linked into the other test projects that
/// check a generated page.</summary>
internal static class GitMergeFile
{
    /// <summary>How many conflicts git finds merging <paramref name="ours"/> and <paramref name="theirs"/> from
    /// <paramref name="ancestor"/>, and the merged text (with conflict markers when there are any).</summary>
    public static (int Conflicts, string Merged) Merge(string ancestor, string ours, string theirs)
    {
        var folder = Directory.CreateTempSubdirectory("merge-file-");
        try
        {
            var (o, a, t) = (Put(folder, "ours", ours), Put(folder, "base", ancestor), Put(folder, "theirs", theirs));
            var start = new ProcessStartInfo("git")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            };
            foreach (var argument in new[] { "merge-file", "-p", o, a, t })
            {
                start.ArgumentList.Add(argument);
            }
            using var git = Process.Start(start)!;
            var merged = git.StandardOutput.ReadToEndAsync();
            var errors = git.StandardError.ReadToEnd();
            git.WaitForExit();
            if (git.ExitCode < 0 || git.ExitCode > 127)
            {
                throw new InvalidOperationException($"git merge-file failed ({git.ExitCode}): {errors}");
            }
            return (git.ExitCode, merged.Result);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static string Put(DirectoryInfo folder, string name, string text)
    {
        var path = Path.Combine(folder.FullName, name);
        File.WriteAllText(path, text);
        return path;
    }
}
