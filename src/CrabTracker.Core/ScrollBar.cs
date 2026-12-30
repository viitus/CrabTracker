namespace CrabTracker.Core;

/// <summary>Contas da barra de rolagem. Track: altura do trilho; rows: linhas visíveis; count: total, sempre maior que rows.</summary>
public readonly record struct ScrollBar(float Track, int Rows, int Count)
{
    public float Handle => Math.Max(16, Track * Rows / Count);
    /// <summary>Distância do topo do trilho ao topo da alça.</summary>
    public float TopOf(int scroll) => (Track - Handle) * scroll / (Count - Rows);
    public int ScrollAt(float top) => Math.Clamp((int)Math.Round(top / (Track - Handle) * (Count - Rows)), 0, Count - Rows);
    /// <summary>Onde a alça foi pega, a partir do topo dela. Fora da alça, o centro: ela pula para o mouse.</summary>
    public float GrabAt(float y, int scroll) => y - TopOf(scroll) is var d && d >= 0 && d <= Handle ? d : Handle / 2;
}
