namespace CrabTracker.Core;

/// <summary>A fonte do jogo não tem reticências, travessão nem aspas curvas.</summary>
public static class GameText
{
    public static string Clean(string s) => s.Replace("…", "...").Replace('–', '-').Replace('—', '-')
        .Replace('“', '"').Replace('”', '"').Replace('‘', '\'').Replace('’', '\'');
}
