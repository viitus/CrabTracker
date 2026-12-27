using CrabTracker.Core;
using Xunit;

public class GameTextTests
{
    [Fact]
    public void ReplacesSignsMissingFromTheGameFont() =>
        Assert.Equal("\"Ação\" - fim... d'água - ok", GameText.Clean("“Ação” – fim… d’água — ok"));
}
