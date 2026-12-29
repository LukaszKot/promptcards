using System.Runtime.CompilerServices;

namespace PromptCards.Learning.UnitTests;

internal static class GoldenFile
{
    private static readonly bool Update = Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1";

    public static string PathOf(string name, [CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, "Golden", name);

    public static void AssertMatches(string name, string actual)
    {
        if (Update)
        {
            File.WriteAllText(PathOf(name), actual);
        }

        Assert.Equal(File.ReadAllText(PathOf(name)), actual);
    }
}
