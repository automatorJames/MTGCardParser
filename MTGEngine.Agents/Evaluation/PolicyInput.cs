using System.Text.Json.Nodes;
using MTGEngine.Core;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// A decision as a model reads it, and as the recording of played games holds it (a line of JSON each): the position from the
/// deciding player's side and the plans they choose among. One place makes it for both, so that what is learned is what is
/// asked. Fair as <see cref="PositionCards"/> is: nothing the player can't know.
/// </summary>
/// <param name="Own">Whether it is the player's own turn.</param>
/// <param name="Stack">What is on the stack, the oldest first.</param>
/// <param name="Combat">Each attacker with its blockers, by their places in <paramref name="Cards"/>; empty outside combat.</param>
/// <param name="Features">The standard evaluation's numbers (<see cref="BoardEvaluator.Features"/>), but 0 for the lands in the opponent's hand, which it counts: they are the real ones, and the player doesn't know them.</param>
/// <param name="Rich">Those of <see cref="PositionFeatures"/>.</param>
public sealed record PolicyInput(int Turn, Step Step, bool Own, IReadOnlyList<PolicyInput.Stacked> Stack, IReadOnlyList<(int Attacker, int[] Blockers)> Combat, IReadOnlyList<double> Features, IReadOnlyList<double> Rich,
    IReadOnlyList<PositionCards.Entry> Cards, IReadOnlyList<PolicyInput.Option> Options)
{
    /// <summary>A target's place when it isn't one of the cards listed.</summary>
    public const int Me = -1, Opponent = -2, OnStack = -3;

    /// <summary>A spell or ability on the stack: its name (an ability's is its source's), whose it is, and its targets, coded as an option's.</summary>
    public sealed record Stacked(string Card, bool Mine, bool Spell, int[] Targets);

    /// <summary>
    /// One plan. <c>Source</c>, <c>Targets</c>, <c>Attack</c> and <c>Block</c> name objects by their place in <see cref="Cards"/>
    /// (or <see cref="Me"/>, <see cref="Opponent"/>, <see cref="OnStack"/>, which also stands for anything not listed).
    /// </summary>
    /// <param name="Kind">pass, land, cast, activate, unlock or other.</param>
    /// <param name="Card">The card played, cast, activated or unlocked; null for passing.</param>
    /// <param name="Source">That card's place, -1 for none.</param>
    /// <param name="Ability">Which ability is activated; of a spell which alternative cost (-1 for none); of a land or a door 1 for the back.</param>
    /// <param name="Attack">The attackers of a plan that says how to attack (empty: no attack); null for one that doesn't.</param>
    /// <param name="Block">A blocker and the attacker it blocks; null for a plan that doesn't say.</param>
    /// <param name="Words">What two judges, the hand-made and a learned one, say of the player's chance once the plan is carried out (on a deal of what is hidden, never the real one); null where they weren't asked.</param>
    public sealed record Option(string Kind, string Card, int Source, int Ability, IReadOnlyList<int> Targets, IReadOnlyList<int> Attack, IReadOnlyList<int[]> Block, int? Mode, IReadOnlyList<double> Words = null);

    /// <summary>A line of the recording read back (its position and options; what came of them is the trainer's to read).</summary>
    public static PolicyInput FromJson(string line)
    {
        var x = JsonNode.Parse(line)!;
        static JsonArray List(JsonNode node) => node as JsonArray ?? [];
        static int[] Ints(JsonNode node) => [.. List(node).Select(v => v!.GetValue<int>())];
        static PositionCards.Entry Card(JsonArray c)
        {
            int At(int i) => i < c.Count ? c[i]!.GetValue<int>() : 0;
            var (card, zone) = (c[0]!.GetValue<string>(), c[1]!.GetValue<string>()[0]);
            return c.Count <= 3 ? new(card, zone, At(2) == 1)
                : new(card, zone, At(2) == 1, At(3) == 1, At(4) == 1, At(5), At(6), At(7), At(8), At(9), At(10) == 1, At(11) == 1, At(12), c.Count > 13 ? At(13) : -1);
        }
        return new(x["turn"]!.GetValue<int>(), Enum.Parse<Step>(x["step"]!.GetValue<string>()), x["own"]!.GetValue<bool>(),
            [.. List(x["onstack"]).Select(s => new Stacked(s![0]!.GetValue<string>(), s[1]!.GetValue<int>() == 1, s[2]!.GetValue<string>() == "spell", Ints(s[3])))],
            [.. List(x["combat"]).Select(c => (c![0]!.GetValue<int>(), Ints(c[1])))],
            [.. List(x["features"]).Select(v => v!.GetValue<double>())], [.. List(x["rich"]).Select(v => v!.GetValue<double>())], [.. List(x["cards"]).Select(c => Card(c!.AsArray()))],
            [.. List(x["options"]).Select(o => new Option(o!["kind"]!.GetValue<string>(), o["card"]?.GetValue<string>(), o["source"]?.GetValue<int>() ?? -1, o["ability"]?.GetValue<int>() ?? -1, Ints(o["targets"]),
                o["attack"] is { } attack ? Ints(attack) : null, o["block"] is { } block ? [.. List(block).Select(Ints)] : null, o["mode"]?.GetValue<int>(),
                o["leaf0"] is { } hand && o["value0"] is { } learned ? [hand.GetValue<double>(), learned.GetValue<double>()] : null))]);
    }

    static readonly int _landsInTheirHand = 2 * BoardEvaluator.Default.Terms.Select(x => x.Name).ToList().IndexOf("LandsInHand") + 1;

    static double[] Known(double[] features)
    {
        features[_landsInTheirHand] = 0;
        return features;
    }

    public static PolicyInput Of(GameState state, PlayerId player, IReadOnlyList<Search.Plan> plans, ImmutableList<LegalAction> actions)
    {
        var cards = PositionCards.Of(state, player);
        var places = new Dictionary<ObjectId, int>();
        for (var i = 0; i < cards.Count; i++)
            places[cards[i].Id] = i;
        int At(ObjectId id) => places.GetValueOrDefault(id, OnStack);
        int Target(TargetRef x) => x.Player is { } who ? who == player ? Me : Opponent : x.Object is { } id ? At(id) : OnStack;
        Option Read(Search.Plan plan)
        {
            var (kind, card, ability) = actions[plan.Action] switch
            {
                PassPriority => ("pass", (ObjectId?)null, -1),
                PlayLand x => ("land", x.Card, x.Back ? 1 : 0),
                CastSpell x => ("cast", x.Card, x.Alternative),
                ActivateAbility x => ("activate", x.Source, x.Index),
                UnlockDoor x => ("unlock", x.Room, x.Back ? 1 : 0),
                TurnFaceUp x => ("other", x.Permanent, 0),
                EndEffect x => ("other", x.Permanent, 1),
                TakeCompanion x => ("other", x.Card, 3),
                TapForMana x => ("other", x.Source, 2),
                _ => ("other", null, -1),
            };
            // (Attackers are a set: in the order of the cards, so that the same plan always reads the same.)
            return new(kind, card is { } id && state.Object(id) is { } source ? PositionCards.NameFor(source, player) : null,
                card is { } own && places.TryGetValue(own, out var place) ? place : -1, ability,
                plan.Targets?.Select(Target).ToArray() ?? [], plan.Attackers?.Select(At).Order().ToArray(), plan.Blocks?.Select(x => new[] { At(x.Blocker), At(x.Attacker) }).ToArray(), plan.Mode);
        }
        return new(state.Turn, state.Step, state.ActivePlayer == player,
            [.. state.Stack.Select(x => new Stacked((x.Spell ?? x.Source) is { } id && state.Object(id) is { } what ? PositionCards.NameFor(what, player) : PositionCards.Unknown,
                x.Controller == player, x.Kind == StackKind.Spell, x.Targets?.Select(Target).ToArray() ?? []))],
            [.. state.Battlefield.Where(x => x.Attacking && places.ContainsKey(x.Id)).Select(x => (places[x.Id],
                state.Battlefield.Where(b => b.Blocks(x.Id) && places.ContainsKey(b.Id)).Select(b => places[b.Id]).ToArray()))],
            Known(BoardEvaluator.Default.Features(state, player)), PositionFeatures.Of(state, player), cards, [.. plans.Select(Read)]);
    }
}
