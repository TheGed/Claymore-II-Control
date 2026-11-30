using System.IO;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.15 (review S1): names read from settings files (a profile's look, a macro set, an app rule's profile /
/// macros / program) become file names. Only a plain file name is allowed: no invalid characters (so no \ / :), no
/// "..", no leading / trailing spaces, at most 100 characters. Anything else is replaced by a harmless name, so a
/// restored backup can't make the app read, write or delete .ini files outside its folders or touch \host\share.
/// The bridge has the same rule (SafeName in Bridge.Settings.cs).</summary>
public static class SafeNames
{
    public const string Unsafe = "_unsafe-name_";

    public static bool IsSafe(string? name) =>
        name is { Length: > 0 and <= 100 } && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !name.Contains("..") && name.Trim() == name;

    /// <summary>The file for <paramref name="name"/> in <paramref name="dir"/>; an unsafe name maps to a file that never exists.</summary>
    public static string FileIn(string dir, string name) => Path.Combine(dir, (IsSafe(name) ? name : Unsafe) + ".ini");
}
