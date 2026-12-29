using CrabTracker.Core;
using Xunit;

public class RecipeStoreTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("crabtracker").FullName;
    string P(string n) => Path.Combine(_dir, n);
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void LoadsShark()
    {
        File.WriteAllText(P("r.json"), """
        [{"achievementId":"Feats_Shaaark","title":"Shaaark!","description":"d","parts":[
          {"evolutionId":"Passive_DorsalFin"},{"evolutionId":"Dash_Dive"},
          {"evolutionId":"Attack_Jaws","specializationId":"Stalker"},{"evolutionId":"Passive_Tail","specializationId":"CaudalFin"}]},
         {"achievementId":"SemPecas","title":"t"}]
        """);
        var logs = new List<string>();
        var r = RecipeStore.Load(P("r.json"), logs.Add);
        Assert.Empty(logs);
        Assert.Equal(4, r[0].Parts.Count);
        Assert.Equal("Stalker", r[0].Parts[2].SpecializationId);
        Assert.Empty(r[1].Parts);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ quebrado")]
    [InlineData("null")]
    public void BadFileGivesEmptyListAndOneLog(string? content)
    {
        if (content != null) File.WriteAllText(P("r.json"), content);
        var logs = new List<string>();
        Assert.Empty(RecipeStore.Load(P("r.json"), logs.Add));
        Assert.Single(logs);
    }

    [Fact]
    public void SettingsRoundTrip()
    {
        new Settings { SelectedAchievementIds = { "Feats_Shaaark", "Feats_Zen" } }.Save(P("sub/s.json"));
        Assert.Equal(new[] { "Feats_Shaaark", "Feats_Zen" }, Settings.Load(P("sub/s.json")).SelectedAchievementIds);
        Assert.Empty(Settings.Load(P("nada.json")).SelectedAchievementIds);
        File.WriteAllText(P("ruim.json"), "{ quebrado");
        Assert.Empty(Settings.Load(P("ruim.json")).SelectedAchievementIds);
    }

    /// <summary>Quem atualiza da 0.8.2 não perde a conquista escolhida nem a posição da caixa.</summary>
    [Theory]
    [InlineData("""{"SelectedAchievementId":"Feats_Zen","BoxRight":40,"BoxTop":27}""", "Feats_Zen")]
    [InlineData("""{"SelectedAchievementId":null,"BoxRight":40}""", "")]
    [InlineData("""{"SelectedAchievementIds":null,"BoxRight":40}""", "")]
    [InlineData("""{"SelectedAchievementIds":["a","a","b","c","d"],"BoxRight":40}""", "a b c")]
    public void OldOrStrangeSettings(string json, string expected)
    {
        File.WriteAllText(P("velho.json"), json);
        var s = Settings.Load(P("velho.json"));
        Assert.Equal(expected, string.Join(" ", s.SelectedAchievementIds));
        Assert.Equal(40, s.BoxRight);
        s.Save(P("velho.json"));
        Assert.DoesNotContain("\"SelectedAchievementId\"", File.ReadAllText(P("velho.json")));
    }
}
