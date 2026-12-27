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
        new Settings { SelectedAchievementId = "Feats_Shaaark" }.Save(P("sub/s.json"));
        Assert.Equal("Feats_Shaaark", Settings.Load(P("sub/s.json")).SelectedAchievementId);
        Assert.Null(Settings.Load(P("nada.json")).SelectedAchievementId);
        File.WriteAllText(P("ruim.json"), "{");
        Assert.Null(Settings.Load(P("ruim.json")).SelectedAchievementId);
    }
}
