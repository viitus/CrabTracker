namespace CrabTracker.Core;

/// <summary>
/// Quando o jogo concede a conquista. Now: na hora em que o objetivo é cumprido; Win: ao vencer a partida;
/// End: na tela de resultado, vencendo ou morrendo; Outside: fora da partida.
/// </summary>
public enum Grant { Now, Win, End, Outside }

/// <summary>
/// O que falta além das peças. Conferido no código do jogo (versão 1.3.3), porque a descrição nem sempre diz.
/// Adds: o progresso soma entre partidas. PartsAreAll: juntar as peças já é a conquista inteira.
/// Note: o que a descrição deixa em dúvida.
/// </summary>
public record Completion(Grant Grant, bool Adds = false, bool PartsAreAll = false, string? Note = null, string? NoteEn = null)
{
    /// <summary>Conquista desconhecida (jogo atualizado): nulo, para não afirmar o que não foi conferido.</summary>
    public static Completion? Of(string achievementId) => All.TryGetValue(achievementId, out var c) ? c : null;

    public string? When(Lang lang) => (Grant, Adds) switch
    {
        (Grant.Now, false) => lang.T("Sai na hora: não precisa vencer", "Unlocks on the spot: no need to win"),
        (Grant.Now, true) => lang.T("Soma entre partidas: não precisa vencer", "Adds up across runs: no need to win"),
        (Grant.Win, false) => lang.T("Só sai se vencer a partida", "Only unlocks if you win the run"),
        (Grant.Win, true) => lang.T("Soma entre partidas, mas só conta se vencer", "Adds up across runs, but only wins count"),
        (Grant.End, _) => lang.T("Sai no fim da partida, vencendo ou morrendo", "Unlocks when the run ends, win or lose"),
        _ => null,
    };

    static readonly Completion Now = new(Grant.Now), Adding = new(Grant.Now, Adds: true), Win = new(Grant.Win), WinAdding = new(Grant.Win, Adds: true);
    static readonly Completion Hoarder = Now with { Note = "Conta o que você tem guardado: não gaste", NoteEn = "Counts what you're holding: don't spend" };
    static readonly Completion Streak = WinAdding with { Note = "Perder na Pressão 20 zera a contagem", NoteEn = "Losing at Pressure 20 resets the count" };
    static readonly Completion SameTime = Now with { Note = "Todos encantados ao mesmo tempo", NoteEn = "All charmed at the same time" };
    static readonly Completion BestHit = Now with { Note = "Num único acerto: não soma", NoteEn = "In a single hit: it doesn't add up" };

    public static readonly IReadOnlyDictionary<string, Completion> All = Build(
        (Now, "Genetic_Spiky Genetic_Opportunistic Genetic_Bullseye Genetic_Grandiose Genetic_Minimalist " +
              "Evolution_Carcinised Evolution_CarcinisedPlus Evolution_Resistant Evolution_Mycologist Evolution_Toxic Evolution_Shifty " +
              "Evolution_Diurnal Evolution_Nocturnal Evolution_BlindingStrike Evolution_Migratory " +
              "Playstyle_ItWasADinosaur Playstyle_Dodgy Playstyle_Dechonked Playstyle_Tourist " +
              "Playstyle_Predator Playstyle_Prey Playstyle_Trickster Playstyle_Imposing Playstyle_Gregarious " +
              "Feats_InARush Feats_InARushPlus Feats_CarciniseThis Feats_CarcinisedPlusPlus Feats_YouShowSpeed Feats_Frens " +
              "Feats_IWannaBeTheVeryBest Feats_Brute Feats_Bruter Feats_Brutest Feats_Ole Feats_HalfPlated Feats_100Coats " +
              "Feats_ShreddersRevenge Feats_Yeet Feats_HowDoYouLikeItThen Feats_Rebellious Feats_Sniped Feats_Eviction Feats_JustParry " +
              "Feats_Wahoo Feats_GetTurtled Feats_BestPilfriends Feats_Disguised Feats_TwoBirdsOneStone Feats_AdventureBuddies"),
        (Now with { PartsAreAll = true }, "Feats_Shaaark"),
        (Now with { Note = "Precisa de 200% ou mais", NoteEn = "Needs 200% or more" }, "Playstyle_Chonkers"),
        (BestHit, "Playstyle_MountainMan Genetic_Bonk Feats_Megabonk Feats_Ultrabonk"),
        (Hoarder, "Playstyle_Hoarder Playstyle_HoarderPlus Playstyle_HoarderPlusPlus"),
        (SameTime, "Feats_ILikeTurtles Feats_DarwinsMusicians Feats_IntrovertParty"),
        (Adding, "Genetic_Explorer Genetic_Alphaest Genetic_Expert Genetic_Independent Genetic_Picky Genetic_Elitist Genetic_Contrarian " +
                 "Evolution_Pollinator Feats_GottaCatchThemAll Feats_MyDestiny Feats_FullHouse Feats_PestControl Feats_PoisonousPalate " +
                 "Cosmetics_EncounterCrabtaur"),
        (Win, "Genetic_SelectivePressure_1 Genetic_SelectivePressure_5 Genetic_SelectivePressure_10 Genetic_SelectivePressure_15 Genetic_SelectivePressure_20 " +
              "Evolution_SelectivePressure_2 Evolution_SelectivePressure_3 Evolution_SelectivePressure_4 Evolution_SelectivePressure_6 Evolution_SelectivePressure_7 " +
              "Evolution_SelectivePressure_8 Evolution_SelectivePressure_9 Evolution_SelectivePressure_11 Evolution_SelectivePressure_12 " +
              "Genetic_EnvoyOfChaos Genetic_Underdog Genetic_Dove Feats_CantTouchThis Feats_Zen Feats_ThePauseMenu Feats_Hardheaded Feats_Endless"),
        (Win with { Note = "Morrer no meio da extinção não conta", NoteEn = "Dying mid-extinction doesn't count" },
              "Feats_Extinction_1 Feats_Extinction_2 Feats_Extinction_3 Feats_Extinction_4 Feats_Extinction_5"),
        (WinAdding, "Feats_Challenger_1 Feats_Challenger_2 Feats_Challenger_3 Feats_Challenger_4 Feats_Challenger_5 Feats_Challenger_6 Feats_Challenger_7 " +
                    "Feats_Challengednt Feats_Gilded Feats_Really Feats_Win Feats_Winner Feats_Winnest Feats_Complete"),
        (Streak, "Feats_Easy Feats_Easier Feats_Easiest"),
        (new(Grant.End, Note: "Você precisa ser quem mais feriu você mesmo", NoteEn: "You must be the one who hurt you the most"), "Evolution_NotEvenYourself"),
        (new(Grant.Outside), "Genetic_ThankYou Feats_FullCast Feats_WeBack"));

    static Dictionary<string, Completion> Build(params (Completion Rule, string Ids)[] groups) =>
        groups.SelectMany(g => g.Ids.Split(' ').Select(id => (id, g.Rule))).ToDictionary(x => x.id, x => x.Rule);
}
