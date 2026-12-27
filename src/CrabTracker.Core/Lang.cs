namespace CrabTracker.Core;

/// <summary>Idioma dos textos do mod: português quando o jogo está em português, inglês em todos os outros.</summary>
public record Lang(bool Portuguese)
{
    public static readonly Lang Pt = new(true), En = new(false);
    public string T(string pt, string en) => Portuguese ? pt : en;
    /// <summary>Texto que vem da receita. Receita antiga, sem inglês, mostra o que tem.</summary>
    public string? Of(string? pt, string? en) => Portuguese ? pt : en ?? pt;
}
