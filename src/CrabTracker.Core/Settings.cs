using System.Text.Json;
using System.Text.Json.Serialization;

namespace CrabTracker.Core;

public class Settings
{
    /// <summary>Uma conquista só, até a versão 0.8.2. Lida uma vez e passada para a lista.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SelectedAchievementId { get; set; }
    public List<string> SelectedAchievementIds { get; set; } = new();

    /// <summary>Mostrar na lista só as conquistas que dá para fazer e marcar.</summary>
    public bool OnlyValid { get; set; }

    /// <summary>Distância da caixa até a direita e o topo durante a partida, em unidades da interface do jogo (tela de 480 x 270).</summary>
    public float BoxRight { get; set; } = 12;
    public float BoxTop { get; set; } = 27;

    public static Settings Load(string path)
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new();
            var ids = (s.SelectedAchievementIds ?? new()).Append(s.SelectedAchievementId);
            s.SelectedAchievementIds = ids.Where(x => !string.IsNullOrEmpty(x)).Select(x => x!).Distinct().Take(Several.Limit).ToList();
            s.SelectedAchievementId = null;
            return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(this));
    }
}
