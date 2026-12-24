using System.Text.Json;
using MTGEngine.Agents.Search;
using MTGEngine.Core;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// What a creature is worth over its body (<see cref="EvaluationTerms.CreatureValue"/>, which counts any ability as 0.2): half as learned from
/// played games, half by what its text does (Worths.json: that less the body's). Learned is how much two value models trained on 80,000 of the
/// search bot's games with the Duskmourn draft decks change their minds when the creature is put on either side of 89 middling positions, on the
/// scale of the body's worth; but those games play some cards badly (Screaming Nemesis came out below Shrewd Storyteller), so it corrects and
/// doesn't decide. The text is each effect in cards times how often it is to be expected in the next two or three turns, one rule for all cards.
/// A creature with flying, first strike, double strike or deathtouch is never worth less than its body.
/// Arabella, Abandoned Doll, a 1/3 whose attacks drain, had been worth less than Ragged Playmate, and lived. A card not in the
/// table is worth its body: the text alone told no more of the learned worth than that.
/// </summary>
public static class Worths
{
    static readonly Lazy<IReadOnlyDictionary<string, double>> _extra = new(() =>
    {
        using var stream = typeof(Worths).Assembly.GetManifestResourceStream("Worths.json");
        return JsonSerializer.Deserialize<Dictionary<string, double>>(stream);
    });

    /// <summary>What the card is worth over its body; 0 for one not known.</summary>
    public static double Extra(CardDefinition card) => _extra.Value.GetValueOrDefault(card.Name);

    /// <summary>The same for a creature on the battlefield: nothing for a face-down one (not looked at) or one that has lost its abilities.</summary>
    public static double Extra(GameObject creature, Characteristics traits) => creature.FaceDown || traits.LostAbilities ? 0 : Extra(creature.Card);

    /// <summary>A harmful effect's targets with each of the opponent's creatures up or down by its <see cref="Extra(GameObject, Characteristics)"/>, best first.</summary>
    public static List<(TargetRef Target, double Score)> Ranked(GameState state, ChooseTargets prompt, List<(TargetRef Target, double Score)> ranked)
    {
        if (ranked.Count < 2 || Heuristics.TargetIntent.Of(state, prompt).Intent != Heuristics.Intent.Harm)
            return ranked;
        double Up(TargetRef target) => target.Object is { } id && state.Object(id) is { Zone: Zone.Battlefield } obj && obj.Controller != prompt.Player
            && Characteristics.Of(state, obj) is { IsCreature: true } traits ? Extra(obj, traits) : 0;
        return ranked.Select(x => x.Score > 0 ? (x.Target, Math.Max(0.01, x.Score + Up(x.Target))) : x).OrderByDescending(x => x.Item2).ToList();
    }
}
