using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace ConsoleUtility;

/// <summary>
/// <c>castcheck rules.jsonl [out.txt]</c>: casts each executable nonland card from the hand of a board with every
/// color of mana and creatures, artifacts, enchantments and graveyard cards on both sides, and lists the cards the
/// engine offers to cast that then don't reach the stack (a mismatch between what it offers and what it casts), the
/// cards whose casting threw, and the cards it never offers to cast (often fine: an unusual target or condition).
/// </summary>
static class CastCheck
{
    /// <summary>
    /// Takes as much as it may: every target it can (the opponent's first), yes to every question, the largest number; passes priority.
    /// Other policies (<see cref="Policy"/>): "lastmode", the last of a spell's modes rather than the first; "frugal", no to every
    /// question (optional costs unpaid, "you may" declined), x of 1 and the fewest targets; "ownside", its own things targeted first; "theirno", the opponent frugal (every "unless they pay" unpaid); "theirturn", instants and flash cards cast in the opponent's turn.
    /// </summary>
    internal sealed class EagerAgent(string policy = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne one when policy == "lastmode" && one.Prompt.StartsWith("Choose a mode", StringComparison.Ordinal) => DecisionResponse.Choose(one.Options.Count - 1),
                ChooseTargets targets when policy == "ownside" => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 1 : 3) : !x.IsObject ? 2 : state.Object(x.Object.Value)?.Controller == targets.Player ? 0 : 2)
                    .Take(targets.Max)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : !x.IsObject ? 0 : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(policy == "frugal" ? Math.Max(targets.Min, 1) : targets.Max)),
                YesNo => new DecisionResponse(Yes: policy != "frugal"),
                ChooseNumber number when policy == "frugal" => new DecisionResponse(Number: Math.Min(number.Max, Math.Max(number.Min, 1))),
                ChooseNumber number => new DecisionResponse(Number: number.Suggested ?? number.Max),
                DivideDamage divide => new DecisionResponse(Amounts: divide.Suggested),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    /// <summary>Which cards a run is about: all, the one named, or those a file lists, one to a line ("@names.txt").</summary>
    internal static Func<CardDefinition, bool> Asked(string only)
    {
        if (only is null)
            return _ => true;
        var names = (only[0] == '@' ? File.ReadAllLines(only[1..]) : [only]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return x => names.Contains(x.Name) || names.Contains(x.Name.Split(" // ")[0]);
    }

    /// <summary>What came of casting a card, the better first.</summary>
    enum Outcome { Fine, Passed, NoEffect, Skipped, NotCast, NotOffered }

    /// <summary>Whether an event changes nothing in the game: bookkeeping, what was paid or refused, flipped, rolled, shown or chosen.</summary>
    internal static bool Nothing(GameEvent x) => x is ResolutionBegan or Resolved or PriorityGiven or Passed or ModesChosen or MTGEngine.Core.ChoiceMade or EffectSkipped
        || x is ChoiceRecorded { Kind: var kind } && kind != "SaddledTurn" && !Filters.Designations.Contains(kind)
        || x is ManaPaid or TappedForMana or ManaAbilityResolved or UnlessPaidDecided or Revealed or LibraryShuffled;

    /// <summary>Whether something came of it: an event that isn't <see cref="Nothing"/>, nor the tapping for mana that a payment after it used.</summary>
    internal static bool Did(IEnumerable<GameEvent> events)
    {
        var all = events.ToList();
        var paid = all.FindLastIndex(x => x is ManaPaid);
        return all.Where((x, i) => !Nothing(x) && !(i < paid && x is ManaAdded or Tapped { By: null })).Any();
    }

    /// <summary>Where an exception was thrown: the first frame in the engine or here.</summary>
    internal static string At(Exception ex) => ex.StackTrace?.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Contains("MTGEngine.Core") || x.Contains("ConsoleUtility")) ?? "";

    /// <summary>Cards that rightly do nothing in every position tried, with why.</summary>
    static readonly Dictionary<string, string> _right = new()
    {
        // What they ask for is too particular for a position: played by hand in MTGEngine.CardTests.
        ["Alter Reality"] = "the target drawn has no color word",
        ["Sleight of Mind"] = "the target drawn has no color word",
        ["Glamerdye"] = "the target drawn has no color word",
        ["Champion of the Path"] = "no Elemental to behold",
        ["Haakon, Stromgald Scourge"] = "cast from the graveyard alone",
        ["Hidetsugu's Second Rite"] = "no player at exactly 10 life",
        ["Edge of Autumn"] = "more than four lands",
        ["Ertai's Trickery"] = "no kicked spell",
        ["Nix"] = "no spell cast for nothing",
        ["Mindblaze"] = "the right name and number aren't guessed",
        ["Mise"] = "the right name isn't guessed",
        ["Proclamation of Rebirth"] = "no creature card of mana value 1",
        ["Psychic Transfer"] = "life totals more than 5 apart",
        ["Rebound"] = "no spell aimed at a player alone",
        ["Clockspinning"] = "the target drawn has no counter",
        ["False Peace"] = "takes combats of a later turn",
        ["Empty City Ruse"] = "takes combats of a later turn",
        ["Visions"] = "only shows and shuffles",
        // Out of scope: what they count is a commander, or a draft.
        ["Skull Storm"] = "counts a commander's casts",
        ["Stinging Study"] = "a commander's mana value",
        ["Majestic Genesis"] = "a commander's mana value",
        ["Visions of Duplicity"] = "two creatures the opponent alone controls may trade places, which changes nothing",
        ["Garbage Fire"] = "a number noted in a draft",
    };

    /// <summary>Why a card that did nothing is no lead: it rightly does nothing here, or was played by hand.</summary>
    static string Known(string card) => _right.GetValueOrDefault(card) ?? Positions.PlayedByHand(card);

    internal static readonly string[] _basics = ["Plains", "Island", "Swamp", "Mountain", "Forest"];

    internal static CardDefinition Basic(string name) => new(name, ManaCost.Free, ["Basic"], ["Land"], [name], null, null, null, [], [], []);

    internal static CardDefinition Vanilla(string name, string cost, IEnumerable<string> types, int? power = null, int? toughness = null) =>
        new(name, ManaCost.Parse(cost), [], [.. types], [], power, toughness, null, [], [], ManaCost.Parse(cost).Colored.Keys.ToImmutableHashSet());

    /// <summary>
    /// A game with every color of mana and creatures, artifacts, enchantments, graveyard and hand cards on both sides,
    /// and the way to add a card to it.
    /// </summary>
    /// <summary>The policy a board's agents take where none is given (abilitycheck's).</summary>
    internal static string DefaultPolicy;

    internal static (Game Game, Func<CardDefinition, int, Zone, ObjectId> Put) Board(string policy = null, IDecisionMaker[] agents = null, int seed = 1, bool bare = false)
    {
        policy ??= DefaultPolicy;
        var library = _basics.SelectMany(name => Enumerable.Repeat(Basic(name), 4)).ToImmutableList();
        var game = Game.Start([new Deck("A", library), new Deck("B", library)], agents ?? [new EagerAgent(policy == "theirno" ? null : policy), new EagerAgent(policy == "theirno" ? "frugal" : null)], seed: seed, handSize: 0, shuffle: false);
        ObjectId Put(CardDefinition definition, int player, Zone zone)
        {
            var id = zone == Zone.Outside ? new ObjectId(GameState.OutsideIds + game.Log.Count) : new ObjectId(game.State.NextObjectId);
            var owner = new PlayerId(player);
            game.Emit(new ObjectCreated(new GameObject(id, definition, owner, owner, zone == Zone.Outside ? zone : Zone.Hand)));
            if (zone is not (Zone.Hand or Zone.Outside))
                game.MoveToZone(id, zone, owner);
            return id;
        }
        if (bare)
            return (game, Put);
        foreach (var name in _basics)
            for (var i = 0; i < 3; i++)
                Put(Basic(name), 0, Zone.Battlefield);
        for (var player = 0; player < 2; player++)
        {
            Put(Vanilla("Bears", "{1}{G}", ["Creature"], 2, 2), player, Zone.Battlefield);
            Put(Vanilla("Construct", "{3}", ["Artifact", "Creature"], 3, 3), player, Zone.Battlefield);
            Put(Vanilla("Totem", "{2}", ["Artifact"]), player, Zone.Battlefield);
            Put(Vanilla("Charm", "{1}{W}", ["Enchantment"]), player, Zone.Battlefield);
            Put(Basic("Forest"), player == 0 ? 1 : 0, Zone.Graveyard);
            Put(Vanilla("Fallen", "{2}{B}", ["Creature"], 2, 1), player, Zone.Graveyard);
            Put(Vanilla("Bolt", "{R}", ["Instant"]), player, Zone.Graveyard);
            Put(Vanilla("Relic", "{3}", ["Artifact"]), player, Zone.Graveyard);
            Put(Vanilla("Aura", "{1}{W}", ["Enchantment"]), player, Zone.Graveyard);
            // Creatures of several colors, types and states: a white flyer, a black goblin with a counter, a tapped blue wizard, a token.
            Put(new CardDefinition("Skyward", ManaCost.Parse("{1}{W}"), [], ["Creature"], ["Bird"], 1, 1, null, [new KeywordLine([new KeywordInstance("Flying")])], ["Flying"], [Color.White]), player, Zone.Battlefield);
            var goblin = Put(new CardDefinition("Grunt", ManaCost.Parse("{B}"), [], ["Creature"], ["Goblin", "Warrior"], 1, 1, null, [], [], [Color.Black]), player, Zone.Battlefield);
            game.Emit(new CountersChanged(goblin, "+1/+1", 1));
            var wizard = Put(new CardDefinition("Adept", ManaCost.Parse("{2}{U}"), [], ["Creature"], ["Human", "Wizard"], 1, 3, null, [], [], [Color.Blue]), player, Zone.Battlefield);
            game.Tap(wizard);
            game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Spirit"], Colors: ["White"], Power: new Fixed(1), Toughness: new Fixed(1)), new PlayerId(player));
            Put(Vanilla("Nonbasic", "", ["Land"]), player, Zone.Battlefield);
        }
        Put(Vanilla("Spare", "{4}", ["Creature"], 4, 4), 0, Zone.Hand);
        Put(Vanilla("Trick", "{U}", ["Instant"]), 0, Zone.Hand);
        Put(Basic("Swamp"), 0, Zone.Hand);
        Put(Vanilla("Their Card", "{4}", ["Creature"], 4, 4), 1, Zone.Hand);
        Put(Vanilla("Their Sorcery", "{2}{R}", ["Sorcery"]), 1, Zone.Hand);
        Put(Vanilla("Their Relic", "{2}", ["Artifact"]), 1, Zone.Hand);
        Put(Basic("Island"), 1, Zone.Hand);
        return (game, Put);
    }

    /// <param name="policy">How the caster chooses (<see cref="EagerAgent"/>); "lastmode" also casts only the modal cards.</param>
    public static void Run(string rulesPath, string outPath, string policy = null, string only = null)
    {
        var all = File.ReadLines(rulesPath)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(IrJson.Deserialize<CardRules>)
            .Where(card => InterpretReport.BlockersOf(card).Count == 0)
            .Select(CardDefinition.From)
            .ToList();
        Positions.Known = all.DistinctBy(x => x.Name).ToDictionary(x => x.Name);
        var cards = all
            .Where(Asked(only))
            .Where(x => !x.IsLand && x.Types.Count > 0)
            .Where(x => policy != "lastmode" || x.Abilities.Any(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(n => n is ModalEffect)))
            .ToList();

        List<string> offeredNotCast = [], threw = [], notOffered = [], skipped = [], noEffect = [], amounts = [];
        var judged = 0;
        var unjudged = new Dictionary<string, int>();
        var cast = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        List<string> slow = [];
        List<string> settled = [], right = [];
        Positions.Aloud = only is not (null or ['@', ..]);
        ChoiceAudit.Install();

        // Casts the card and resolves it: all of the stack, or in a position with other things on it (named) only the spell and what it triggers.
        (Outcome Outcome, string Detail) Try(Game game, ObjectId id, CardDefinition card, string policy, string position)
        {
            var offers = game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Where(x => x.Card == id && x.Alternative is not (Game.ForetellExile or Game.PlotExile or Game.SuspendCast)).ToList();
            // "alternative": an alternative way to cast it (overload, evoke, dash, …) where it has one offered; the rest aren't counted.
            if (policy == "alternative" && !offers.Any(x => x.Alternative != -1))
                return (Outcome.Passed, null);
            if (offers.OrderBy(x => (x.Alternative == -1) == (policy != "alternative") ? 0 : 1).FirstOrDefault() is not { } offer)
                return (Outcome.NotOffered, null);
            var before = game.Log.Count;
            game.Take(offer, new PlayerId(0));
            if (!game.Log.Skip(before).OfType<SpellCast>().Any(x => x.Item.Spell == id) && game.State.Object(id)?.Zone == Zone.Hand)
                return (Outcome.NotCast, offer.ToString());
            // What resolving it (and what it triggers) skipped at run time.
            var resolving = game.Log.Count;
            var item = game.Log.Skip(before).OfType<SpellCast>().LastOrDefault(x => x.Item.Spell == id)?.Item;
            var snapshot = AmountCheck.Snapshot(game.State);
            if (position is not null && item is not null)
                Positions.ResolveOne(game, item.Id);
            else
                game.ResolveStack();
            // What it did, in numbers, against what its text says.
            // (Not a spell copied as it was cast, by conspire, replicate, casualty and the like: the copies do it again.)
            if (item is not null && !card.IsPermanentCard && !game.Log.Skip(before).OfType<SpellCopied>().Any())
            {
                var differ = AmountCheck.Differences(game.State, item, game.Log.Skip(resolving).ToList(), snapshot);
                if (differ is not null)
                    judged++;
                else if (AmountCheck.Unjudged is { } why)
                    unjudged[why] = unjudged.GetValueOrDefault(why) + 1;
                if (differ is { Count: > 0 })
                    amounts.Add($"{card.Name}{(position is null ? "" : $" ({position})")}: {string.Join("; ", differ)}");
            }
            if (Positions.Aloud)
            {
                Console.WriteLine($"-- on the stack: {string.Join("; ", snapshot.State.Stack.Select(x => $"{x.Spell} {x} {(x.Controller == new PlayerId(0) ? "yours" : "theirs")} -> {string.Join(",", x.Targets)}"))}");
                Console.WriteLine($"-- {position ?? "plain"}, {policy ?? "eager"}: {offer}");
                foreach (var evt in game.Log.Skip(before))
                    Console.WriteLine("   " + evt);
            }
            var skips = game.Log.Skip(resolving).OfType<EffectSkipped>().Select(x => $"{x.Kind}: {x.Why}").Distinct().ToList();
            if (skips.Count > 0)
                return (Outcome.Skipped, string.Join("; ", skips));
            // A spell that resolved without changing anything but where it is (often a wrong reference, or a condition that never holds).
            return (!card.IsPermanentCard && !Did(game.Log.Skip(resolving).Where(x => !(x is ZoneMoved moved && moved.Object == id))) ? Outcome.NoEffect : Outcome.Fine, null);
        }

        // The position in which the card does something, or null; the outcome is then the best that was seen.
        string Elsewhere(CardDefinition card, ref Outcome outcome, ref string detail)
        {
            // (A card without a mana cost is suspended, melded or cast by another card: never from the hand.)
            if (card.NoManaCost && outcome == Outcome.NotOffered)
                return null;
            foreach (var position in Positions.All)
                foreach (var choosing in Positions.Policies)
                {
                    var (game, put) = Positions.Arrange(position, choosing);
                    var (now, what) = Try(game, put(card, 0, Zone.Hand), card, choosing, position);
                    if (now < outcome)
                        (outcome, detail) = (now, what);
                    if (now == Outcome.Fine)
                        return position;
                    // (Whether it's offered doesn't hang on how the players choose.)
                    if (now == Outcome.NotOffered)
                        break;
                }
            return null;
        }
        for (var n = 0; n < cards.Count; n++)
        {
            var card = cards[n];
            ChoiceAudit.Current = card.Name;
            if (n % 1000 == 0)
                Console.Error.WriteLine($"{n:N0} cards, {clock.Elapsed.TotalSeconds:F0}s");
            var started = clock.Elapsed;
            var (game, Put) = Board(policy);
            AmountCheck.Declines = policy == "frugal";
            try
            {
                var id = Put(card, 0, Zone.Hand);
                game.Emit(new SummoningSicknessCleared(new PlayerId(0)));
                game.Emit(new SummoningSicknessCleared(new PlayerId(1)));
                // "theirturn": instants and flash cards only, cast in the opponent's main phase.
                var active = new PlayerId(policy == "theirturn" ? 1 : 0);
                if (policy == "theirturn" && !(card.IsInstant || card.Keywords.Contains("Flash")))
                    continue;
                game.Emit(new TurnBegan(2, active));
                game.Emit(new StepBegan(Step.Main1, active));

                var (outcome, detail) = Try(game, id, card, policy, null);
                // A card the plain board does nothing with goes through the other positions: the first in which it does something settles it.
                var settledIn = outcome is Outcome.Fine or Outcome.Passed || policy is not null ? null : Elsewhere(card, ref outcome, ref detail);
                if (settledIn is not null)
                    settled.Add($"{card.Name} ({settledIn})");
                switch (outcome)
                {
                    case Outcome.Passed:
                        continue;
                    case Outcome.NotOffered when card.NoManaCost || Known(card.Name) is not null:
                        right.Add($"{card.Name}: {(card.NoManaCost ? "has no mana cost" : Known(card.Name))}");
                        continue;
                    case Outcome.NotOffered:
                        notOffered.Add(card.Name);
                        continue;
                    case Outcome.NotCast:
                        offeredNotCast.Add($"{card.Name} ({detail})");
                        continue;
                    case Outcome.Skipped when Known(card.Name) is { } known:
                        right.Add($"{card.Name}: {known}");
                        break;
                    case Outcome.Skipped:
                        skipped.Add($"{card.Name}: {detail}");
                        break;
                    case Outcome.NoEffect when Known(card.Name) is { } why:
                        right.Add($"{card.Name}: {why}");
                        break;
                    case Outcome.NoEffect:
                        noEffect.Add(card.Name);
                        break;
                }
                cast++;
            }
            catch (Exception ex)
            {
                threw.Add($"{card.Name}: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]} {At(ex)}");
            }
            finally
            {
                if ((clock.Elapsed - started).TotalSeconds > 1)
                {
                    slow.Add($"{card.Name} {(clock.Elapsed - started).TotalSeconds:F1}s");
                    Console.Error.WriteLine($"slow: {slow[^1]}");
                }
            }
        }

        var lines = new List<string>
        {
            $"{cards.Count:N0} executable nonland cards: {cast:N0} cast, {offeredNotCast.Count:N0} offered but not cast, {skipped.Count:N0} skipped something as they resolved, {noEffect.Count:N0} resolved with no effect ({right.Count:N0} more rightly so or played by hand), {settled.Count:N0} only did something in another position than the first, {amounts.Count:N0} of {judged:N0} judged differ in amount, {threw.Count:N0} threw, {notOffered.Count:N0} not offered",
            "",
            "Offered but not cast:",
        };
        lines.AddRange(offeredNotCast.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Threw:");
        lines.AddRange(threw.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Skipped as it resolved:");
        lines.AddRange(skipped.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Resolved with no effect:");
        lines.AddRange(noEffect.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Rightly without effect here:");
        lines.AddRange(right.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Amounts that differ from the text (what was judged: drawn, milled, discarded, life, damage, tokens, counters, power and toughness):");
        lines.AddRange(amounts.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Not judged in amount, most often first:");
        lines.AddRange(unjudged.OrderByDescending(x => x.Value).Take(60).Select(x => $"  {x.Value,6:N0}  {x.Key}"));
        lines.Add("");
        lines.Add("Did something only in another position than the first:");
        lines.AddRange(settled.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Slow (over a second):");
        lines.AddRange(slow.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Not offered:");
        lines.AddRange(notOffered.Select(x => "  " + x));
        ChoiceAudit.Uninstall();
        lines.Add("");
        lines.AddRange(ChoiceAudit.Report());
        if (outPath is not null)
            File.WriteAllLines(outPath, lines);
        foreach (var line in lines.Take(3))
            Console.WriteLine(line);
        Console.WriteLine($"offered but not cast: {string.Join(", ", offeredNotCast.Take(30))}");
        Console.WriteLine($"threw: {string.Join(" | ", threw.Take(10))}");
    }
}
