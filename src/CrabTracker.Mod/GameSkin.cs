using Il2CppTMPro;
using UnityEngine;

namespace CrabTracker.Mod;

/// <summary>Fonte, sprites e cores do próprio jogo, achados na memória. Nada é copiado para o mod.</summary>
class GameSkin
{
    public static readonly Color Ink = Hex(0x3F201D), Soft = Hex(0x7C4B46), Value = Hex(0x905751),
        Good = Hex(0x296126), Bad = Hex(0xB90D0D), Paper = Hex(0xDECEA2);

    /// <summary>Sprite e a cor lisa usada se ele não estiver carregado.</summary>
    static readonly Dictionary<string, Color> Wanted = new()
    {
        ["tooltip_box_taller"] = Paper, ["settings_main_box"] = Hex(0xEDC97D),
        ["boxes_empty"] = Hex(0xF3DEA7), ["boxes"] = Hex(0xDBAD6D), ["boxes_hovered"] = Hex(0xE5C496),
        ["etiquette_rarity_box_common"] = Hex(0xACD33E), ["etiquette_rarity_box_rare"] = Hex(0x8CDBFF), ["etiquette_rarity_box_legendary"] = Hex(0xFFE657),
        ["etiquette_rarity_box_boss"] = Hex(0xFF7E23), ["check_icon"] = Good, ["x_on_top_box"] = Bad,
        ["mini_lock_icon"] = Soft, ["star_icon_big"] = Hex(0xE7B319), ["locked_box"] = Hex(0xA9844D),
        ["slider_bar_box"] = Hex(0xC7B992), ["slider_bar"] = Value,
    };

    readonly Dictionary<string, Sprite> _sprites = new();
    readonly Action<string> _log;
    float _nextSearch, _wait = 5f;
    string _lastReport = "";

    public GameSkin(Action<string> log) => _log = log;
    public TMP_FontAsset? Font { get; private set; }

    /// <summary>Muda quando os recursos são recarregados, para a interface ser refeita.</summary>
    public int Version { get; private set; }

    /// <summary>Cena nova traz outros recursos: procura já.</summary>
    public void SearchNow() { _nextSearch = 0; _wait = 5f; }

    /// <summary>Procura o que falta em intervalos crescentes: a busca percorre tudo que está carregado.</summary>
    public bool Ready()
    {
        var complete = Font != null && Wanted.Keys.All(k => _sprites.TryGetValue(k, out var s) && s != null);
        if (complete || Time.realtimeSinceStartup < _nextSearch) return Font != null;
        _nextSearch = Time.realtimeSinceStartup + _wait;
        _wait = Math.Min(60f, _wait * 2);

        if (Font == null)
            foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                if (f != null && f.name == "UI_DefaultFont") { Font = f; break; }
        foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
            if (s != null && s.name is { } n && Wanted.ContainsKey(n) && (!_sprites.TryGetValue(n, out var old) || old == null)) _sprites[n] = s;

        var missing = Wanted.Keys.Where(k => !_sprites.TryGetValue(k, out var s) || s == null).ToList();
        var report = $"fonte {(Font != null ? "ok" : "ausente")}, sprites ausentes: {(missing.Count == 0 ? "nenhum" : string.Join(", ", missing))}";
        if (report != _lastReport) { _lastReport = report; Version++; _log("Visual: " + report); }
        return Font != null;
    }

    public Sprite? Sprite(string name) => _sprites.TryGetValue(name, out var s) && s != null ? s : null;
    public static Color Fallback(string name) => Wanted[name];
    static Color Hex(int c) => new((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
}
