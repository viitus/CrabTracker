using System.Text.Json;
using CrabTracker.Core;
using Xunit;

public class ShippedRecipesTests
{
    [Fact]
    public void EveryIdExistsInTheGame()
    {
        var recipes = RecipeStore.Load(Path.Combine(AppContext.BaseDirectory, "recipes.json"), m => Assert.Fail(m));
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dados-do-jogo.json")));
        var evos = doc.RootElement.GetProperty("evolutions").EnumerateArray().ToDictionary(e => e.GetProperty("id").GetString()!);
        var achievements = doc.RootElement.GetProperty("achievements").EnumerateArray().Select(a => a.GetProperty("id").GetString()).ToHashSet();
        Assert.NotEmpty(recipes);
        foreach (var r in recipes)
        {
            Assert.Contains(r.AchievementId, achievements);
            foreach (var p in r.Parts.Concat(r.Helps).Concat(r.Hurts))
            {
                Assert.True(evos.ContainsKey(p.EvolutionId), p.EvolutionId);
                if (p.SpecializationId != null)
                    Assert.Contains(p.SpecializationId, evos[p.EvolutionId].GetProperty("specs").EnumerateArray().Select(s => s.GetProperty("id").GetString()));
            }
        }
    }

    /// <summary>A pressão escrita na receita tem de ser a que aparece na descrição do jogo.</summary>
    [Fact]
    public void SetupMatchesTheGameDescription()
    {
        var recipes = RecipeStore.Load(Path.Combine(AppContext.BaseDirectory, "recipes.json"), m => Assert.Fail(m));
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dados-do-jogo.json")));
        var text = doc.RootElement.GetProperty("achievements").EnumerateArray().ToDictionary(a => a.GetProperty("id").GetString()!, a => a.GetProperty("description").GetString()!);
        Assert.Equal(recipes.Count, recipes.Select(r => r.AchievementId).Distinct().Count());
        foreach (var (id, d) in text)
        {
            var m = System.Text.RegularExpressions.Regex.Match(d, @"Pressão (\d+)( ou maior)?");
            if (!m.Success) continue;
            var setup = recipes.SingleOrDefault(r => r.AchievementId == id)?.Setup;
            Assert.True(setup != null, id);
            Assert.Equal((int.Parse(m.Groups[1].Value), m.Groups[2].Success), (setup!.Pressure, setup.OrHigher));
        }
    }

    [Fact]
    public void AffinityGoalsMatchTheGameDescription()
    {
        var recipes = RecipeStore.Load(Path.Combine(AppContext.BaseDirectory, "recipes.json"), m => Assert.Fail(m));
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dados-do-jogo.json")));
        var names = new Dictionary<string, string> { ["Predador"] = "Predator", ["Presa"] = "Prey", ["Ladino"] = "Trickster", ["Coativo"] = "Imposing", ["Sociável"] = "Gregarious" };
        var checkedGoals = 0;
        foreach (var a in doc.RootElement.GetProperty("achievements").EnumerateArray())
        {
            var m = System.Text.RegularExpressions.Regex.Match(a.GetProperty("description").GetString()!, @"(\d+) ou mais de afinidade de (\w+)");
            if (!m.Success) continue;
            var r = recipes.Single(x => x.AchievementId == a.GetProperty("id").GetString());
            Assert.Equal((names[m.Groups[2].Value], int.Parse(m.Groups[1].Value)), (r.Affinity, r.AffinityGoal));
            checkedGoals++;
        }
        Assert.Equal(5, checkedGoals);
    }

    /// <summary>O Golpe Carapaça Espinhoso só dobra o dano das Espinhas: sem elas não devolve nada.</summary>
    [Theory]
    [InlineData("Feats_GetTurtled")]
    [InlineData("Genetic_Spiky")]
    public void ReturningDamageNeedsSpines(string id) =>
        Assert.Contains(new Part("Passive_Spines", null), RecipeStore.Load(Path.Combine(AppContext.BaseDirectory, "recipes.json"), m => Assert.Fail(m)).Single(r => r.AchievementId == id).Parts);

    /// <summary>Nada pode ajudar e atrapalhar ao mesmo tempo, nem se repetir; toda dica existe nos dois idiomas.</summary>
    [Fact]
    public void HelpListsAreConsistent()
    {
        foreach (var r in RecipeStore.Load(Path.Combine(AppContext.BaseDirectory, "recipes.json"), m => Assert.Fail(m)))
        {
            Assert.Empty(r.Helps.Intersect(r.Hurts));
            Assert.Equal(r.Helps.Count, r.Helps.Distinct().Count());
            Assert.Equal(r.Tip == null, r.TipEn == null);
        }
    }

    [Theory]
    [InlineData("Playstyle_Hoarder")]
    [InlineData("Playstyle_HoarderPlus")]
    [InlineData("Playstyle_HoarderPlusPlus")]
    public void HoarderKnowsWhichGeneticsGiveMutagen(string id)
    {
        var r = RecipeStore.Load(Path.Combine(AppContext.BaseDirectory, "recipes.json"), m => Assert.Fail(m)).Single(r => r.AchievementId == id);
        SetupAdvisor A(Lang lang) => new(new Dictionary<string, EvolutionInfo>(), g => g, lang);
        Assert.Equal(new FitAdvice(Fit.Helps, "dá Pontos de Mutágeno"), A(Lang.Pt).ForGenetic(r, "Stubborn"));
        Assert.Equal(new FitAdvice(Fit.Helps, "grants Mutagen Points"), A(Lang.En).ForGenetic(r, "Stubborn", splicing: true));
        Assert.Equal(Fit.Helps, A(Lang.Pt).ForGenetic(r, "Grandiose").Fit);
        Assert.Equal(Fit.Impossible, A(Lang.Pt).ForGenetic(r, "Simple").Fit);
        Assert.Equal(Fit.None, A(Lang.Pt).ForGenetic(r, "Standard").Fit);
    }
}
