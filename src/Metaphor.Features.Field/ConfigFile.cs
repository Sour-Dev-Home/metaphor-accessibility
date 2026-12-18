using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Features.Field;

/// <summary>A small file of the mod's own in its config folder, such as the map bookmarks (#877) or the visited exits
/// (#2169): read once with a size cap, then written whole, newest first, off the caller's thread. A file that couldn't
/// be read is kept as <c>&lt;name&gt;.bad</c> before the first save replaces it. Every problem goes to the caller's
/// <c>problem</c>, led by what the file holds ("map bookmarks: ..."); none stops the game.</summary>
internal static class ConfigFile
{
    /// <summary>The text of <paramref name="path"/>, or null when there is none; <c>Unreadable</c> when a file is
    /// there but too big (over <paramref name="maxSize"/> bytes) or couldn't be read, said to
    /// <paramref name="problem"/> as <paramref name="what"/>'s.</summary>
    public static (string? Text, bool Unreadable) Read(string path, int maxSize, string what, Action<string> problem)
    {
        try
        {
            if (!File.Exists(path))
            {
                return (null, false);
            }
            if (new FileInfo(path).Length > maxSize)
            {
                problem(what + ": the file is too big, so it was left unread");
                return (null, true);
            }
            return (File.ReadAllText(path), false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            problem(what + ": couldn't read the file: " + exception.GetType().Name);
            return (null, true);
        }
    }

    /// <summary>A writer of <paramref name="path"/> through a temporary file. Before its first write, while
    /// <paramref name="keepOld"/> says so, the file there is moved to <c>&lt;name&gt;.bad</c>.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A file that can't be written must never stop the game.")]
    public static LatestWriter Writer(string path, string what, Func<bool> keepOld, Action<string> problem)
    {
        var keptOld = false;
        return new LatestWriter(text =>
        {
            try
            {
                // Set only once the old file is safe, so a move that fails is tried again on the next save.
                if (!keptOld && keepOld())
                {
                    if (File.Exists(path))
                    {
                        File.Move(path, path + ".bad", overwrite: true);
                        problem(what + ": the unreadable file was kept as " + Path.GetFileName(path) + ".bad");
                    }
                    keptOld = true;
                }
                var temporary = path + ".tmp";
                File.WriteAllText(temporary, text);
                File.Move(temporary, path, overwrite: true);
            }
            catch (Exception exception)
            {
                problem(what + ": couldn't save the file: " + exception.GetType().Name);
            }
        });
    }
}
