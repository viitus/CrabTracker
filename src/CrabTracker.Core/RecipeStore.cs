using System.Text.Json;

namespace CrabTracker.Core;

public static class RecipeStore
{
    static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static IReadOnlyList<Recipe> Load(string path, Action<string> log)
    {
        try
        {
            var list = JsonSerializer.Deserialize<List<Recipe>>(File.ReadAllText(path), Options)
                       ?? throw new JsonException("arquivo vazio");
            return list.Select(r => r with { Description = r.Description ?? "", Parts = r.Parts ?? Array.Empty<Part>(), Helps = r.Helps ?? Array.Empty<Part>(), Hurts = r.Hurts ?? Array.Empty<Part>() }).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            log($"Receitas não carregadas ({path}): {e.Message}");
            return Array.Empty<Recipe>();
        }
    }
}
