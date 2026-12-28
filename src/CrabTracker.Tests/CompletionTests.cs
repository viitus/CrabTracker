using System.Text.Json;
using CrabTracker.Core;
using Xunit;

/// <summary>Quando cada conquista sai: na hora, só vencendo, ou somando entre partidas.</summary>
public class CompletionTests
{
    static Dictionary<string, string> Game()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dados-do-jogo.json")));
        return doc.RootElement.GetProperty("achievements").EnumerateArray().ToDictionary(a => a.GetProperty("id").GetString()!, a => a.GetProperty("description").GetString()!);
    }

    [Fact]
    public void EveryAchievementOfTheGameIsCovered() => Assert.Equal(Game().Keys.OrderBy(x => x), Completion.All.Keys.OrderBy(x => x));

    /// <summary>O caso real: ter o Pedregoso não basta, é preciso uma pedrada de 200, e não é preciso vencer.</summary>
    [Fact]
    public void MountainMan()
    {
        var c = Completion.Of("Playstyle_MountainMan")!;
        Assert.False(c.PartsAreAll);
        Assert.Equal("Num único acerto: não soma", c.Note);
        Assert.Equal("Sai na hora: não precisa vencer", c.When(Lang.Pt));
        Assert.Equal("Unlocks on the spot: no need to win", c.When(Lang.En));
    }

    [Theory]
    [InlineData("Feats_Shaaark", Grant.Now, false)]
    [InlineData("Genetic_Dove", Grant.Win, false)]
    [InlineData("Feats_PestControl", Grant.Now, true)]
    [InlineData("Feats_Win", Grant.Win, true)]
    [InlineData("Evolution_NotEvenYourself", Grant.End, false)]
    public void Rules(string id, Grant grant, bool adds) => Assert.Equal((grant, adds), (Completion.Of(id)!.Grant, Completion.Of(id)!.Adds));

    /// <summary>Descrição que fala em vencer ou concluir uma partida nunca pode dizer "não precisa vencer".</summary>
    [Fact]
    public void AgreesWithTheGameDescription()
    {
        foreach (var (id, d) in Game())
        {
            var win = System.Text.RegularExpressions.Regex.IsMatch(d, @"^(Vença|Conclua (uma partida|a |todos)|Finalize|Derrote uma partida)");
            Assert.True(!win || Completion.Of(id)!.Grant == Grant.Win, id);
            if (d.Contains("única partida") || d.Contains("mesma partida")) Assert.False(Completion.Of(id)!.Adds, id);
        }
    }

    [Fact]
    public void NotesExistInBothLanguages() => Assert.All(Completion.All, x => Assert.Equal(x.Value.Note == null, x.Value.NoteEn == null));

    [Fact]
    public void UnknownAchievementSaysNothing() => Assert.Null(Completion.Of("Feats_Novo"));
}
