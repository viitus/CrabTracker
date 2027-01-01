namespace CrabTracker.Core;

/// <summary>
/// Teimoso: em cada escolha, de evolução ou de ponto de interesse, o jogo põe o ícone de DNA em uma só carta.
/// Ele conta as vezes em que outra foi pega, e a conquista só sai com zero. Trocar as cartas e pular não contam.
/// </summary>
public static class Stubborn
{
    public const string Genetic = "Stubborn";

    public static bool Wanted(Recipe r) => r.Setup?.Genetic == Genetic;

    /// <param name="marked">Esta carta tem o ícone.</param>
    /// <param name="offered">Alguma carta na tela tem.</param>
    /// <param name="recommended">Outra conquista acompanhada recomenda esta carta; só então vale avisar que ela põe tudo a perder.</param>
    public static Verdict For(bool marked, bool offered, bool recommended) =>
        marked ? Verdict.Needed : offered && recommended ? Verdict.Blocks : Verdict.None;
}
