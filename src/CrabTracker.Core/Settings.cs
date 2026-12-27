using System.Text.Json;

namespace CrabTracker.Core;

public class Settings
{
    public string? SelectedAchievementId { get; set; }

    /// <summary>Distância da caixa até a direita e o topo durante a partida, em unidades da interface do jogo (tela de 480 x 270).</summary>
    public float BoxRight { get; set; } = 12;
    public float BoxTop { get; set; } = 27;

    public static Settings Load(string path)
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(this));
    }
}
