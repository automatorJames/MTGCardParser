using System.Collections.Immutable;
using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace ConsoleUtility;

/// <summary>
/// <c>abilitycheck rules.jsonl [out.txt] [every]</c>: puts each executable permanent card (or every Nth) on the
/// battlefield of the <see cref="CastCheck"/> board and runs its abilities one at a time, each on a board of its own: a
/// triggered ability by making its event happen (the permanent deals 2 damage, dies, attacks, becomes tapped; a step
/// begins; a spell is cast; a card is drawn or discarded), or, for an event this tool can't stage, as though it had
/// just happened (about the permanent itself, a fitting permanent or a player, with 2 as the event's amount); an
/// activated ability if the engine offers it. Lists what the abilities skipped as they resolved, by kind with the
/// cards, the abilities that threw, the abilities that resolved and changed nothing, and the triggers a staged event
/// did not set off. Where <c>castcheck</c> covers spells and what entering triggers, this covers what a permanent
/// does afterwards. Most of what it lists is the board's doing (an amount that is zero here, a filter nothing
/// fits): it is a list to read for the ones that aren't.
/// </summary>
static class AbilityCheck
{
    /// <summary>Abilities that rightly do nothing in every position tried ("Card", or "Card [trigger 1]" and "Card [ability 0]" by their place), with why.</summary>
    static readonly Dictionary<string, string> _right = new()
    {
    };

    /// <summary>The kinds of counters a card's abilities speak of, so that what removes or counts them has some.</summary>
    static IEnumerable<string> CountersNamed(CardDefinition card) => card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes)
        .OfType<CounterSpec>().Select(x => x.Kind)
        .Where(x => !string.IsNullOrEmpty(x) && x.ToLowerInvariant() is not ("-1/-1" or "stun" or "age" or "any")).Distinct().ToList();

    public static void Run(string rulesPath, string outPath, int every, string only = null)
    {
        var all = File.ReadLines(rulesPath)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(IrJson.Deserialize<CardRules>)
            .Where(card => InterpretReport.BlockersOf(card).Count == 0)
            .Select(CardDefinition.From)
            .ToList();
        Positions.Known = all.DistinctBy(x => x.Name).ToDictionary(x => x.Name);
        var cards = all
            .Where(x => x.IsPermanentCard && x.Types.Count > 0)
            .Where((_, i) => i % Math.Max(1, every) == 0)
            .Where(CastCheck.Asked(only))
            .ToList();
        // What did something only in another position than the first, by position; what rightly does nothing, with why.
        var settled = new SortedDictionary<string, int>(StringComparer.Ordinal);
        List<string> right = [], byHand = [];
        var aloud = Positions.Aloud = only is not (null or ['@', ..]);

        var skips = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        // Abilities that resolved and changed nothing, and triggers that never reached the stack, by what they are.
        var idle = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        // What an ability did, in numbers, against what its text says (AmountCheck), where it's judged.
        List<string> amounts = [];
        var judged = 0;
        var unjudged = new Dictionary<string, int>();
        // The one ability of this card waiting on the stack, with the board before it resolves; resolved, its differences.
        (StackItem Item, AmountCheck.Before Before, int From)? Waiting(Game game, ObjectId source) =>
            game.State.Stack is [var item] && item.Source == source && item.Spell is null ? (item, AmountCheck.Snapshot(game.State), game.Log.Count) : null;
        void Judge(Game game, (StackItem Item, AmountCheck.Before Before, int From)? waiting, string what)
        {
            if (waiting is not { } w)
                return;
            if (AmountCheck.Differences(game.State, w.Item, game.Log.Skip(w.From).ToList(), w.Before) is not { } differ)
            {
                if (AmountCheck.Unjudged is { } why)
                    unjudged[why] = unjudged.GetValueOrDefault(why) + 1;
                return;
            }
            judged++;
            if (differ.Count > 0 && _right.Keys.FirstOrDefault(x => x.EndsWith(" [amount]") && what.StartsWith(x[..^" [amount]".Length])) is { } known)
                right.Add($"{what}: {_right[known]}");
            else if (differ.Count > 0 && Positions.PlayedByHand(what.Split(" [")[0]) is { } test)
                byHand.Add($"{what}: {string.Join("; ", differ)}: {test}");
            else if (differ.Count > 0)
                amounts.Add($"{what}: {string.Join("; ", differ)}");
        }
        var unstacked = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var silent = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        // Activated abilities not offered on the board, by why.
        var withheld = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        List<string> threw = [];
        int triggers = 0, activations = 0, notOffered = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var you = new PlayerId(0);

        void Note(Game game, int from, string card)
        {
            foreach (var skip in game.Log.Skip(from).OfType<EffectSkipped>().Select(x => $"{x.Kind}: {x.Why}").Distinct())
            {
                if (!skips.TryGetValue(skip, out var names))
                    skips[skip] = names = [];
                if (names.Count == 0 || names[^1] != card)
                    names.Add(card);
            }
        }

        // What happened from the first resolution on: nothing but bookkeeping means the ability did nothing; null when nothing resolved.
        bool? Idle(Game game, int from)
        {
            var log = game.Log.Skip(from).ToList();
            var began = log.FindIndex(x => x is ResolutionBegan);
            if (began < 0)
                return null;
            return !CastCheck.Did(log.Skip(began + 1));
        }

        void Add(SortedDictionary<string, List<string>> into, string key, string card)
        {
            if (!into.TryGetValue(key, out var names))
                into[key] = names = [];
            names.Add(card);
        }

        // The same for one triggered ability: what its own resolution did; null when it never triggered.
        bool? IdleTrigger(Game game, int from, ObjectId id, int index)
        {
            var log = game.Log.Skip(from).ToList();
            if (log.OfType<Triggered>().FirstOrDefault(x => x.Item.Source == id && x.Item.AbilityIndex == index) is not { } triggered)
                return null;
            var began = log.FindIndex(x => x is ResolutionBegan r && r.StackId == triggered.Item.Id);
            if (began < 0)
                return true;
            return !CastCheck.Did(Own(log, triggered.Item, began));
        }

        // What happened as an item on the stack resolved (from its ResolutionBegan at <began>), and as what it set off of its own did: "when you do, tap target creature" is a
        // trigger apart (Reflexive.cs), which goes on the stack once it is over.
        static List<GameEvent> Own(List<GameEvent> log, StackItem item, int began)
        {
            var ended = log.FindIndex(began, x => x is Resolved r && r.StackId == item.Id);
            var own = log.Skip(began + 1).Take((ended < 0 ? log.Count : ended) - began - 1).ToList();
            foreach (var then in ended < 0 ? [] : log.Skip(ended).TakeWhile(x => x is not ResolutionBegan).OfType<Triggered>().Where(x => x.Item.Source == item.Source && x.Item.Description?.Contains(": When ") == true).ToList())
                if (log.FindIndex(ended, x => x is ResolutionBegan r && r.StackId == then.Item.Id) is >= 0 and var later)
                    own.AddRange(Own(log, then.Item, later));
            return own;
        }

        // Whether any triggering of that ability did something as it resolved.
        bool TriggerDid(Game game, int from, ObjectId id, int index)
        {
            var log = game.Log.Skip(from).ToList();
            foreach (var triggered in log.OfType<Triggered>().Where(x => x.Item.Source == id && x.Item.AbilityIndex == index))
            {
                var began = log.FindIndex(x => x is ResolutionBegan r && r.StackId == triggered.Item.Id);
                if (began < 0)
                    continue;
                var own = Own(log, triggered.Item, began);
                // (An ability that only chooses, for later: the choice is what it does.)
                var says = MTGRulesIR.Lowering.NodeWalker.Nodes(game.State.Object(id)?.Card.Abilities.ElementAtOrDefault(index)).OfType<Effect>().ToList();
                if (CastCheck.Did(own) || own.Any(x => x is ChoiceRecorded) && says.All(x => x is ChooseEffect or ChooseOption)
                    || own.Any(x => x is Revealed or LibraryShuffled) && says.All(x => x is LookAt or Shuffle))
                    return true;
            }
            return false;
        }

        // The card in another position, on the battlefield or in the graveyard; it enters before the turn's events, so they set its triggers off.
        // (Arranged once for each card: what its other abilities and other ways of choosing need is taken from there.)
        (string Card, Dictionary<string, (Game Game, ObjectId Id, int From)> Kept) inPositions = (null, []);
        (Game Game, ObjectId Id, Func<CardDefinition, int, Zone, ObjectId> Put, int From) InPosition(CardDefinition card, string position, string policy, Zone zone)
        {
            // (What a card asks as it enters, an option or a color, is answered by each of them in its own way.)
            var asks = card.Abilities.Any(x => x is ReplacementAbility && MTGRulesIR.Lowering.NodeWalker.Nodes(x).Any(n => n is ChooseOption or ChooseEffect));
            var key = $"{card.Name}|{position}|{zone}{(asks ? policy : "")}";
            if (card.Name != inPositions.Card)
                inPositions = (card.Name, []);
            if (inPositions.Kept.TryGetValue(key, out var kept))
            {
                var (again, puts) = Positions.Again(kept.Game, policy);
                return (again, kept.Id, puts, kept.From);
            }
            ObjectId id = default;
            var from = 0;
            var (game, put) = Positions.Arrange(position, policy, (game, put) =>
            {
                id = put(card, 0, zone);
                from = game.Log.Count;
                if (zone != Zone.Battlefield)
                    return id;
                if (Game.IsRoom(game.State.Object(id)))
                {
                    game.Emit(new ChoiceRecorded(id, "Doors", "Front"));
                    game.Emit(new DoorUnlocked(id, false, false, you));
                    game.Emit(new ChoiceRecorded(id, "Doors", "Both"));
                    game.Emit(new DoorUnlocked(id, true, true, you));
                }
                if (position is "ahead" or "your upkeep" or "begin" && card.Subtypes.Contains("Case"))
                    game.Emit(new ChoiceRecorded(id, "Solved", "true"));
                Positions.Wear(game, card, id);
                foreach (var kind in position == "used" ? [] : CountersNamed(card))
                    game.Emit(new CountersChanged(id, kind, position switch { "rich" => 4, "stack" => 2, "story, later" => 10, _ => 1 }));
                return id;
            });
            if (game.State.Object(id) is { Tapped: true, Zone: Zone.Battlefield })
                game.Untap(id);
            inPositions.Kept[key] = (Positions.Again(game, null).Game, id, from);
            return (game, id, put, from);
        }

        string Settle(string position)
        {
            settled[position] = settled.GetValueOrDefault(position) + 1;
            return position;
        }

        // Where a triggered ability that did nothing on the plain board does something: by what happens in the position itself, or by its event staged there.
        string TriggerElsewhere(CardDefinition card, int index, TriggeredAbility ability)
        {
            foreach (var zone in new[] { Zone.Battlefield, Zone.Graveyard })
                foreach (var position in zone == Zone.Battlefield ? Positions.ForPermanents : ["story", "after combat"])
                    foreach (var choosing in Positions.Few)
                        try
                        {
                            var (game, id, put, from) = InPosition(card, position, choosing, zone);
                            var said = game.Log.Count;
                            var below = game.State.Stack.Select(x => x.Id).ToHashSet();
                            // (One that attacked is left tapped: for what untaps it.)
                            if ((position == "attack" || position != "rich" && MTGRulesIR.Lowering.NodeWalker.Nodes(ability.Effect).Any(x => x is Untap)) && zone == Zone.Battlefield && game.State.Object(id) is { Zone: Zone.Battlefield })
                                game.Tap(id);
                            if (!TriggerDid(game, from, id, index) && game.State.Object(id)?.Zone == zone && Happen(ability.Trigger, game, id, put))
                                Positions.ResolveAbove(game, below);
                            foreach (var way in TriggerDid(game, from, id, index) || game.State.Object(id)?.Zone != zone ? [] : Ways(ability.Trigger, game, id, put))
                            {
                                below = game.State.Stack.Select(x => x.Id).ToHashSet();
                                if (MTGRulesIR.Lowering.NodeWalker.Nodes(ability.Effect).Any(x => x is Untap) && game.State.Object(id) is { Tapped: false, Zone: Zone.Battlefield })
                                    game.Tap(id);
                                way();
                                Positions.ResolveAbove(game, below);
                                if (TriggerDid(game, from, id, index) || game.State.Over)
                                    break;
                            }
                            // (That it never triggered doesn't hang on how the players choose.)
                            if (!game.Log.Skip(from).OfType<Triggered>().Any(x => x.Item.Source == id && x.Item.AbilityIndex == index))
                                break;
                            if (!TriggerDid(game, from, id, index))
                                continue;
                            if (aloud)
                            {
                                Console.WriteLine($"-- trigger {index} in {position}, {choosing ?? "eager"}, from {zone}");
                                foreach (var evt in game.Log.Skip(Math.Min(said, game.Log.ToList().FindIndex(x => x is Triggered t && t.Item.Source == id && t.Item.AbilityIndex == index))))
                                    Console.WriteLine("   " + evt);
                            }
                            return Settle(position);
                        }
                        catch (Positions.Lost)
                        {
                            break;
                        }
                        catch (Exception ex)
                        {
                            threw.Add($"{card.Name} [trigger {index}, {position}]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]} {CastCheck.At(ex)}");
                            return null;
                        }
            return null;
        }

        // Likewise for an activated ability not offered there, or that did nothing.
        string UseElsewhere(CardDefinition card, int index, PlayerId? by = null)
        {
            var who = by ?? you;
            var untaps = card.Abilities.ElementAtOrDefault(index) is { } used && MTGRulesIR.Lowering.NodeWalker.Nodes(used).Any(x => x is Untap);
            foreach (var zone in new[] { Zone.Battlefield, Zone.Graveyard, Zone.Hand })
                foreach (var position in zone == Zone.Battlefield ? Positions.ForPermanents : ["rich", "story", "blocks"])
                    foreach (var choosing in Positions.Few)
                        try
                        {
                            var (game, id, _, _) = InPosition(card, position, choosing, zone);
                            // (One that attacked, or of an earlier turn, tapped still: for what untaps it.)
                            if (untaps && zone == Zone.Battlefield && position is "attack" or "your upkeep" or "story" && game.State.Object(id) is { Zone: Zone.Battlefield })
                                game.Tap(id);
                            // ("Only your opponents may activate this ability": they do, in their own turn.)
                            if (who != you)
                            {
                                game.Emit(new TurnBegan(game.State.Turn + 1, who));
                                game.Emit(new StepBegan(Step.Main1, who));
                                game.Emit(new PriorityGiven(who));
                            }
                            if (game.LegalActions(who).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == id && x.Index == index) is not { } action)
                                break;
                            var from = game.Log.Count;
                            game.Take(action, who);
                            // (A mana ability used for the pool, "sacrifice a Saproling: add one mana of any color", has given its mana already.)
                            if (game.Log.Skip(from).OfType<ManaAdded>().Any(x => x.Source == id) && MakesMana(card.Abilities[index]))
                                return Settle(position);
                            if (game.Log.Skip(from).OfType<AbilityActivated>().FirstOrDefault(x => x.Item.Source == id)?.Item is not { } item)
                                continue;
                            var began = game.Log.Count;
                            var before = AmountCheck.Snapshot(game.State);
                            Positions.ResolveOne(game, item.Id);
                            if (aloud)
                            {
                                Console.WriteLine($"-- ability {index} in {position}, {choosing ?? "eager"}, from {zone}: {action.Text}");
                                foreach (var evt in game.Log.Skip(from))
                                    Console.WriteLine("   " + evt);
                            }
                            if (!CastCheck.Did(game.Log.Skip(began)))
                                continue;
                            return Settle(position);
                        }
                        catch (Positions.Lost)
                        {
                            break;
                        }
                        catch (Exception ex)
                        {
                            threw.Add($"{card.Name} [ability {index}, {position}]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]} {CastCheck.At(ex)}");
                            return null;
                        }
            return null;
        }

        // A mana ability is offered to nobody: it is used in paying. Whether it does: in some position, all else of its controller's that
        // makes mana tapped, something can be paid for with it and not without it, and a spell for that is cast.
        bool Pays(CardDefinition card, int index)
        {
            var abilities = new List<Ability>();
            for (var i = 0; i < card.Abilities.Count; i++)
                if (i != index && MakesMana(card.Abilities[i]))
                    // (Its limits and what its mana may be spent on with it: "spend this mana only" stands for the ability before it.)
                    while (card.Abilities.ElementAtOrDefault(i + 1) is ActivationLimits or StaticAbility { Effect: ManaRestriction })
                        i++;
                else
                    abilities.Add(card.Abilities[i]);
            var alone = card with { Abilities = [.. abilities], Subtypes = [.. card.Subtypes.Where(x => !CastCheck._basics.Contains(x))] };
            try
            {
                // (Then without what it does as it enters: a land is gone where nothing was returned for it.)
                foreach (var (alike, position) in Positions.ForPermanents.Select(x => (alone, x)).Concat(Positions.ForPermanents.Select(x => (alone with { Abilities = [.. abilities.Where(a => a is not TriggeredAbility)] }, x))))
                {
                    inPositions = (null, []);
                    if (Losing(alike, position))
                        continue;
                    var (game, id, put, _) = InPosition(alike, position, null, Zone.Battlefield);
                    if (game.State.Object(id) is not { Zone: Zone.Battlefield })
                        continue;
                    foreach (var other in game.State.Battlefield.Where(x => x.Controller == you && x.Id != id && !x.Tapped && (x.Card.IsLand || x.Card.Abilities.Any(MakesMana))).ToList())
                        game.Tap(other.Id);
                    GameObject[] spent =
                    [
                        null, .. ((CardDefinition[])
                        [
                            CastCheck.Vanilla("Probe", "{9}", ["Artifact", "Creature"], 5, 5) with { Supertypes = ["Legendary"], Subtypes = [.. Positions.Named(card).Where(x => x.Vocabulary == "CreatureType").Select(x => x.Word)] },
                            CastCheck.Vanilla("Colored Probe", "{3}{W}{U}{B}{R}{G}", ["Enchantment", "Creature"], 5, 5) with { Supertypes = ["Legendary"], Subtypes = [.. Positions.Named(card).Where(x => x.Vocabulary == "CreatureType").Select(x => x.Word)] },
                            CastCheck.Vanilla("Instant Probe", "{4}{W}{U}{B}{R}{G}", ["Instant"]),
                            CastCheck.Vanilla("Sorcery Probe", "{4}{W}{U}{B}{R}{G}", ["Sorcery"]),
                            CastCheck.Vanilla("Walker Probe", "{4}{W}{U}{B}{R}{G}", ["Planeswalker"]),
                            CastCheck.Vanilla("Shapeshifter", "{X}{9}", ["Creature"], 5, 5) with { Keywords = ["Changeling", "Devoid"], Abilities = [new KeywordLine([new KeywordInstance("Changeling"), new KeywordInstance("Devoid")])] },
                            .. Colors.All.Select(x => CastCheck.Vanilla($"{x} Probe", $"{{9}}{{{ManaCost.Symbol(x)}}}", ["Creature"], 5, 5)),
                        ]).Select(x => put(x, 0, Zone.Hand)).ToList().Select(x => game.State.Object(x)),
                    ];
                    // What is paid besides for a spell that is kicked or face down, a permanent turned face up, a cumulative upkeep and a power-up ability.
                    var hero = put(CastCheck.Vanilla("Hero Probe", "{9}", ["Artifact", "Creature"], 5, 5) with { Abilities = [new ActivatedAbility([new PayMana(["{9}"])], new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1))), new ActivationLimits([new Timing("PowerUp")])] }, 0, Zone.Battlefield);
                    ManaPayment.Purpose[] besides =
                    [
                        new(Spell: spent[1] with { CastWith = ["Kicked"] }), new(Spell: spent[1] with { FaceDown = true }),
                        new(Special: ManaPayment.TurnFaceUp, Activating: game.State.Object(hero)), new(Special: ManaPayment.CumulativeUpkeep, Activating: game.State.Object(id)),
                        new(Activating: game.State.Object(hero), Ability: (game.State.Object(hero).Card.Abilities[0] as ActivatedAbility).Effect),
                    ];
                    var (without, _) = Positions.Again(game, null);
                    without.MoveToZone(id, Zone.Exile);
                    foreach (var pool in new[] { "", "CCCC", "W", "U", "B", "R", "G" })
                    {
                        foreach (var one in new[] { game, without })
                        {
                            one.Emit(new PoolEmptied(you));
                            foreach (var kind in pool.GroupBy(x => x))
                                one.Emit(new ManaAdded(you, kind.Key == 'C' ? null : Colors.All.First(x => ManaCost.Symbol(x) == kind.Key.ToString()), kind.Count()));
                        }
                        foreach (var cost in new[] { $"{{{pool.Length + 1}}}", "{W}", "{U}", "{B}", "{R}", "{G}", "{C}" })
                            foreach (var purpose in spent.Select(x => x is null ? null : new ManaPayment.Purpose(Spell: x)).Append(new ManaPayment.Purpose(Activating: game.State.Object(id))).Concat(besides))
                                if (ManaPayment.CanPay(game.State, you, ManaCost.Parse(cost), purpose: purpose) && !ManaPayment.CanPay(without.State, you, ManaCost.Parse(cost), purpose: purpose))
                                {
                                    if (aloud)
                                        Console.WriteLine($"-- mana ability {index} in {position}: pays {cost} beside {(pool == "" ? "nothing" : pool)} for {purpose?.Spell?.Card.Name ?? (purpose is null ? "anything" : "an ability")}");
                                    if (purpose is not null)
                                        return true;
                                    // (Cast in truth.)
                                    var spell = put(CastCheck.Vanilla("Paid For", cost, ["Artifact"]), 0, Zone.Hand);
                                    game.Emit(new StepBegan(Step.Main1, you));
                                    while (game.State.Stack.Count > 0)
                                        game.ResolveStack();
                                    game.Emit(new PriorityGiven(you));
                                    if (!game.LegalActions(you).OfType<CastSpell>().Any(x => x.Card == spell))
                                        return true;
                                    game.Take(new CastSpell(spell), you);
                                    return game.Log.OfType<SpellCast>().Any(x => x.Item.Spell == spell);
                                }
                    }
                }
                return false;
            }
            catch (Exception ex)
            {
                threw.Add($"{card.Name} [mana ability {index}]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]} {CastCheck.At(ex)}");
                return true;
            }
            finally
            {
                inPositions = (null, []);
            }
        }

        bool Losing(CardDefinition card, string position)
        {
            try { InPosition(card, position, null, Zone.Battlefield); return false; }
            catch (Positions.Lost) { return true; }
        }

        static bool MakesMana(Ability ability) =>
            ability is ActivatedAbility { Effect: var effect } && MTGRulesIR.Lowering.NodeWalker.Nodes(effect).Any(x => x is AddMana) && TargetSlots.Of([effect]).Count() == 0;

        // Whether a lead is no lead: known to be right, or done elsewhere.
        bool Cleared(string card, string which, Func<string> elsewhere)
        {
            if (_right.TryGetValue(card, out var why) || _right.TryGetValue($"{card} [{which}]", out why))
            {
                right.Add($"{card} [{which}]: {why}");
                return true;
            }
            if (elsewhere() is not null)
                return true;
            if (Positions.PlayedByHand(card) is not { } test)
                return false;
            byHand.Add($"{card} [{which}]: {test}");
            return true;
        }

        (Game Game, ObjectId Id, Func<CardDefinition, int, Zone, ObjectId> Put) Staged(CardDefinition card)
        {
            var (game, put) = CastCheck.Board();
            var (same, id) = Board(card, game, put);
            return (same, id, put);
        }

        (Game Game, ObjectId Id) Board(CardDefinition card, Game on = null, Func<CardDefinition, int, Zone, ObjectId> with = null)
        {
            var (game, put) = on is null ? CastCheck.Board() : (on, with);
            var id = put(card, 0, Zone.Battlefield);
            // An aura or equipment is on something.
            if (card.Subtypes.Contains("Aura") || card.Subtypes.Contains("Equipment"))
                if (game.State.Battlefield.FirstOrDefault(x => x.Controller == you && x.Id != id && Characteristics.Of(game.State, x).IsCreature) is { } wearer)
                    game.Emit(new Attached(id, wearer.Id));
            game.Emit(new SummoningSicknessCleared(you));
            game.Emit(new SummoningSicknessCleared(new PlayerId(1)));
            game.Emit(new TurnBegan(2, you));
            game.Emit(new StepBegan(Step.Main1, you));
            game.CheckStateAndTriggers();
            game.ResolveStack();
            // A permanent that enters tapped is checked as on a later turn, untapped.
            if (game.State.Object(id) is { Tapped: true, Zone: Zone.Battlefield })
                game.Untap(id);
            return (game, id);
        }

        ChoiceAudit.Install();
        for (var n = 0; n < cards.Count; n++)
        {
            var card = cards[n];
            ChoiceAudit.Current = card.Name;
            if (n % 1000 == 0)
                Console.Error.WriteLine($"{n:N0} cards, {clock.Elapsed.TotalSeconds:F0}s");

            for (var index = 0; index < card.Abilities.Count; index++)
            {
                if (card.Abilities[index] is not TriggeredAbility ability)
                    continue;
                // Entering is what castcheck resolves.
                if (ability.Trigger is ObjectEvent { Subject: null or Self, Events: var events } && events.All(x => x is "EntersTheBattlefield" or "Enters"))
                    continue;
                try
                {
                    var (game, id, put) = Staged(card);
                    if (game.State.Object(id) is not { Zone: Zone.Battlefield })
                        continue;
                    var from = game.Log.Count;
                    var staged = Happen(ability.Trigger, game, id, put);
                    if (!staged)
                        game.ForceTrigger(id, ability, index, SubjectOf(ability.Trigger, game, id), 2);
                    game.CheckStateAndTriggers();
                    var waiting = Waiting(game, id);
                    game.ResolveStack();
                    Judge(game, waiting, $"{card.Name} [trigger {index}]");
                    triggers++;
                    Note(game, from, card.Name);
                    if (aloud)
                    {
                        Console.WriteLine($"-- trigger {index} ({(staged ? "staged" : "forced")}): {Describe(ability.Trigger)} -> {Describe(ability.Effect)}");
                        foreach (var evt in game.Log.Skip(from))
                            Console.WriteLine("   " + evt);
                    }
                    var key = $"{Describe(ability.Trigger)} -> {Describe(ability.Effect)}";
                    var nothing = IdleTrigger(game, from, id, index);
                    if (nothing == false || Cleared(card.Name, $"trigger {index}", () => TriggerElsewhere(card, index, ability)))
                        continue;
                    if (nothing is null)
                        Add(staged ? silent : unstacked, key, $"{card.Name} [trigger {index}]");
                    else
                        Add(idle, (staged ? "" : "(forced) ") + key, $"{card.Name} [trigger {index}]");
                }
                catch (Exception ex)
                {
                    threw.Add($"{card.Name} [trigger {index}]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]} {CastCheck.At(ex)}");
                }
            }

            int offered;
            try
            {
                var (first, firstId) = Board(card);
                var offers = first.LegalActions(you).OfType<ActivateAbility>().Where(x => x.Source == firstId).ToList();
                offered = offers.Count;
                var asked = withheld.Values.Sum(x => x.Count);
                for (var i = 0; i < card.Abilities.Count; i++)
                    if (card.Abilities[i] is ActivatedAbility && !offers.Any(x => x.Index == i)
                        && (first.WhyNotActivatable(firstId, i, you) ?? "(offered under another index)") is { } why
                        && !Cleared(card.Name, $"ability {i}", () => MakesMana(card.Abilities[i]) && Pays(card, i) ? Settle("paying") : UseElsewhere(card, i, why == "opponents only" ? new PlayerId(1) : you)))
                        Add(withheld, why, $"{card.Name} [ability {i}]");
                notOffered += withheld.Values.Sum(x => x.Count) > asked ? 1 : 0;
            }
            catch (Exception ex)
            {
                threw.Add($"{card.Name} [board]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]} {CastCheck.At(ex)}");
                continue;
            }
            for (var which = 0; which < offered; which++)
                try
                {
                    var (game, id) = Board(card);
                    if (game.LegalActions(you).OfType<ActivateAbility>().Where(x => x.Source == id).ElementAtOrDefault(which) is not { } action)
                        continue;
                    // An equip or reconfigure ability is checked moving the equipment, not re-attaching it where the board put it.
                    if (card.Abilities.ElementAtOrDefault(action.Index) is ActivatedAbility { Effect: Attach { Attachment: Self } or ModalEffect } && game.State.Object(id)?.AttachedTo is not null)
                        game.Emit(new Attached(id, null));
                    var from = game.Log.Count;
                    game.Take(action, you);
                    var waiting = Waiting(game, id);
                    game.ResolveStack();
                    Judge(game, waiting, $"{card.Name} [{action.Text}]");
                    activations++;
                    Note(game, from, card.Name);
                    if (aloud)
                    {
                        Console.WriteLine($"-- ability {which}: {action.Text}");
                        foreach (var evt in game.Log.Skip(from))
                            Console.WriteLine("   " + evt);
                    }
                    if (Idle(game, from) == true && !Cleared(card.Name, $"ability {action.Index}", () => UseElsewhere(card, action.Index)))
                        Add(idle, $"activated -> {action.Text}", $"{card.Name} [ability {action.Index}]");
                }
                catch (Exception ex)
                {
                    threw.Add($"{card.Name} [ability {which}]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]} {CastCheck.At(ex)}");
                }
        }

        var lines = new List<string>
        {
            $"{cards.Count:N0} executable permanent cards: {triggers:N0} triggered abilities run, {activations:N0} activated abilities run ({notOffered:N0} cards with one not offered), {skips.Sum(x => x.Value.Count):N0} skips of {skips.Count:N0} kinds, {idle.Sum(x => x.Value.Count):N0} changed nothing, {unstacked.Sum(x => x.Value.Count) + silent.Sum(x => x.Value.Count):N0} triggers never reached the stack, {amounts.Count:N0} of {judged:N0} judged differ in amount, {threw.Count:N0} threw; {right.Count:N0} rightly do nothing, {byHand.Count:N0} without a position that suits them were played by hand, {settled.Values.Sum():N0} did something only in another position than the first",
            "",
            "Settled in another position:",
        };
        lines.AddRange(settled.Select(x => $"  {x.Value,5:N0}  {x.Key}"));
        lines.Add("");
        lines.Add("Rightly without effect here:");
        lines.AddRange(right.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Without a position that suits them, or in other numbers than the text's, and played by hand:");
        lines.AddRange(byHand.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Threw:");
        lines.AddRange(threw.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Amounts that differ from the text (drawn, milled, discarded, life, damage, tokens, counters, power and toughness):");
        lines.AddRange(amounts.Select(x => "  " + x));
        lines.Add("");
        lines.Add("Not judged in amount, most often first:");
        lines.AddRange(unjudged.OrderByDescending(x => x.Value).Take(40).Select(x => $"  {x.Value,6:N0}  {x.Key}"));
        lines.Add("");
        lines.Add("Activated abilities not offered on the board (why, then the cards):");
        foreach (var (why, names) in withheld.OrderByDescending(x => x.Value.Count))
        {
            lines.Add($"  {names.Count,5}  {why}");
            // All of them but the mana abilities payment uses, which are many and expected.
            var shown = why == "mana ability" ? 12 : int.MaxValue;
            lines.Add("        " + string.Join("; ", names.Distinct().Take(shown)) + (names.Distinct().Count() > shown ? "; …" : ""));
        }
        lines.Add("");
        lines.Add("Skipped as it resolved (kind: why, then the cards):");
        foreach (var (kind, names) in skips.OrderByDescending(x => x.Value.Count))
        {
            lines.Add($"  {names.Count,4}  {kind}");
            lines.Add("        " + string.Join("; ", names));
        }
        lines.Add("");
        lines.Add("Triggered abilities that resolved and changed nothing (trigger -> effect, then the cards):");
        foreach (var (kind, names) in idle.Where(x => !x.Key.StartsWith("activated")).OrderByDescending(x => x.Value.Count))
        {
            lines.Add($"  {names.Count,4}  {kind}");
            lines.Add("        " + string.Join("; ", names));
        }
        lines.Add("");
        lines.Add("Activated abilities that resolved and changed nothing:");
        foreach (var (kind, names) in idle.Where(x => x.Key.StartsWith("activated")).OrderBy(x => x.Value[0], StringComparer.Ordinal))
            lines.Add($"  {string.Join("; ", names.Distinct())}: {kind["activated -> ".Length..]}");
        lines.Add("");
        lines.Add("Triggered abilities that never reached the stack though forced (no target, most often):");
        foreach (var (kind, names) in unstacked.OrderByDescending(x => x.Value.Count))
        {
            lines.Add($"  {names.Count,4}  {kind}");
            lines.Add("        " + string.Join("; ", names));
        }
        lines.Add("");
        lines.Add("Triggered abilities their staged event did not set off (a filter the staging doesn't fit, a condition, no target):");
        foreach (var (kind, names) in silent.OrderByDescending(x => x.Value.Count))
        {
            lines.Add($"  {names.Count,4}  {kind}");
            lines.Add("        " + string.Join("; ", names));
        }
        ChoiceAudit.Uninstall();
        lines.Add("");
        lines.AddRange(ChoiceAudit.Report());
        if (outPath is not null)
        {
            System.IO.File.WriteAllLines(outPath, lines);
            // Every card by what happened to it, one per line, for comparing one run with another.
            System.IO.File.WriteAllLines(Path.ChangeExtension(outPath, ".cards.tsv"),
                idle.Where(x => !x.Key.StartsWith("activated")).SelectMany(x => x.Value.Select(name => $"idle\t{x.Key}\t{name}"))
                    .Concat(idle.Where(x => x.Key.StartsWith("activated")).SelectMany(x => x.Value.Select(name => $"idle-activated\t{x.Key}\t{name}")))
                    .Concat(unstacked.SelectMany(x => x.Value.Select(name => $"unstacked\t{x.Key}\t{name}")))
                    .Concat(silent.SelectMany(x => x.Value.Select(name => $"silent\t{x.Key}\t{name}")))
                    .Concat(skips.SelectMany(x => x.Value.Select(name => $"skipped\t{x.Key}\t{name}")))
                    .Distinct().OrderBy(x => x, StringComparer.Ordinal));
        }
        foreach (var line in lines.Take(1))
            Console.WriteLine(line);
        foreach (var (kind, names) in skips.OrderByDescending(x => x.Value.Count).Take(25))
            Console.WriteLine($"  {names.Count,4}  {kind}  e.g. {string.Join("; ", names.Take(3))}");
        Console.WriteLine($"threw: {string.Join(" | ", threw.Take(10))}");
    }

    static string Describe(Event trigger) =>
        trigger switch
        {
            ObjectEvent objects => $"{(objects.Subject is null or Self ? "this" : "one")} {string.Join("|", objects.Events)}",
            PlayerEvent player => $"player {player.Event}",
            PlayerAction action => $"player {action.Action}",
            PhaseEvent phase => $"at {phase.At?.Phase}",
            EffectEvent effect => $"effect {effect.Effect?.GetType().Name}",
            _ => trigger?.GetType().Name ?? "none",
        };

    static string Describe(Effect effect) =>
        effect switch
        {
            Sequence { Steps: [var first, ..] } => Describe(first) + ", …",
            Optional optional => $"may {Describe(optional.Effect)}",
            Conditional conditional => $"if {conditional.If?.GetType().Name}: {Describe(conditional.Then)}",
            LetVariable let => Describe(let.Effect),
            Lasting lasting => Describe(lasting.Effect),
            _ => effect?.GetType().Name ?? "none",
        };

    /// <summary>
    /// Makes the event a trigger waits for happen; false when this tool has no way to stage it (the trigger is then
    /// forced).
    /// </summary>
    internal static bool Happen(Event trigger, Game game, ObjectId id, Func<CardDefinition, int, Zone, ObjectId> put)
    {
        var you = new PlayerId(0);
        var opponent = new PlayerId(1);
        var source = game.State.Object(id);
        switch (trigger)
        {
            case ObjectEvent { Events: [var name, ..] } objects:
            {
                var theirsFirst = name.EndsWith("ToYou");
                ObjectId? about = objects.Subject switch
                {
                    null or Self => id,
                    ObjectSelector { Quantifier: Quantifier.Attached } => source.AttachedTo,
                    ObjectSelector selector => game.State.Battlefield.Where(x => x.Id != id && !x.IsToken).OrderBy(x => (x.Controller == you) == theirsFirst ? 1 : 0)
                        .FirstOrDefault(x => Filters.Matches(game.State, selector.Filter is null ? null : selector.Filter with { Zone = null }, x, source.Controller, id))?.Id,
                    _ => null,
                };
                // Nothing on the board fits ("whenever a legendary creature you control enters", "a ninja you control"): a spare
                // permanent that does, put onto the battlefield (its entering is the event, for an entering trigger).
                if (about is null && objects.Subject is ObjectSelector { Quantifier: not Quantifier.Attached } wanted
                    && SpareSubjects().FirstOrDefault(spare => Filters.Matches(game.State, wanted.Filter is null ? null : wanted.Filter with { Zone = null },
                        new GameObject(new ObjectId(game.State.NextObjectId), spare, you, you, Zone.Battlefield), source.Controller, id)) is { } fitting)
                {
                    var staged = put(fitting, 0, Zone.Battlefield);
                    if (name is "EntersTheBattlefield" or "Enters")
                        return true;
                    about = staged;
                }
                if (about is not { } subject || game.State.Object(subject) is not { } thing)
                    return false;
                var other = thing.Controller == you ? opponent : you;
                var combat = name.Contains("Combat");
                switch (name)
                {
                    case "DealsCombatDamageToAPlayer" or "DealsDamageToAPlayer" or "DealsCombatDamageToAnOpponent" or "DealsDamageToAnOpponent" or "DealsCombatDamage" or "DealsDamage"
                        or "DealsCombatDamageToAPlayerOrPlaneswalker" or "DealsDamageToAPlayerOrPlaneswalker":
                        game.DealDamage(subject, TargetRef.Of(other), 2, combat);
                        return true;
                    case "DealsCombatDamageToYou" or "DealsDamageToYou":
                        game.DealDamage(subject, TargetRef.Of(you), 2, combat);
                        return true;
                    case "IsDealtDamage" or "IsDealtCombatDamage":
                        if (game.State.Battlefield.FirstOrDefault(x => x.Controller == opponent && x.Id != subject && Characteristics.Of(game.State, x).IsCreature) is not { } dealer)
                            return false;
                        game.DealDamage(dealer.Id, TargetRef.Of(subject), 1, combat);
                        return true;
                    case "Dies" or "IsPutIntoAGraveyardFromTheBattlefield" or "LeavesTheBattlefield":
                        game.MoveToZone(subject, Zone.Graveyard, thing.Owner);
                        return true;
                    case "Attacks":
                    case "AttacksAnOpponent" or "AttacksAPlayer" or "AttacksAPlayerAlone" when thing.Controller == you:
                        game.Emit(new StepBegan(Step.DeclareAttackers, thing.Controller));
                        game.Emit(new AttackersDeclared(thing.Controller, [subject], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(subject, TargetRef.Of(thing.Controller == you ? opponent : you))));
                        return true;
                    case "BecomesTarget" or "BecomesTheTarget":
                        Positions.Aim(game, put, TargetRef.Of(subject), opponent);
                        return true;
                    case "BecomesTapped":
                        game.Tap(subject);
                        return true;
                    case "Blocks" or "BecomesBlocked":
                        return Block(game, subject, blocks: name == "Blocks");
                    case "EntersTheBattlefield" or "Enters" when subject != id:
                        put(thing.Card, thing.Controller == you ? 0 : 1, Zone.Battlefield);
                        return true;
                    default:
                        return false;
                }
            }
            // An ability activated: one after another of those offered, until one of them is what it asks for.
            case PlayerAction { Action: "Activate" or "ActivatesExhaustAbility" }:
            {
                if (source is null)
                    return false;
                game.Emit(new PriorityGiven(you));
                foreach (var offer in game.LegalActions(you).OfType<ActivateAbility>().DistinctBy(x => x.Source).Take(25).ToList())
                {
                    if (!game.LegalActions(you).OfType<ActivateAbility>().Any(x => x == offer))
                        continue;
                    var said = game.Log.Count;
                    game.Take(offer, you);
                    game.CheckStateAndTriggers();
                    if (game.Log.Skip(said).OfType<Triggered>().Any(x => x.Item.Source == id))
                        return true;
                }
                return true;
            }
            case PhaseEvent { At: { } at } when Conditions.StepOf(at.Phase) is { } step && at.Whose is not PlayerSelector { Kind: PlayerKind.EnchantedPlayer }:
            {
                var whose = at.Whose is PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents } ? opponent : you;
                if (whose == opponent)
                    game.Emit(new TurnBegan(3, opponent));
                game.Emit(new StepBegan(step, whose));
                return true;
            }
            case CombatEncounterEvent { Subject: null or Self } encounter:
                return Block(game, id, blocks: encounter.Encounter is "Blocks" or "BlocksOrBecomesBlockedBy");
            // An opponent's spell: in their turn, with lands of their own and an instant beside the cards the board gives them.
            case SpellCastEvent { Caster: PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents } } theirs:
            {
                foreach (var land in CastCheck._basics)
                    for (var i = 0; i < 2; i++)
                        put(CastCheck.Basic(land), 1, Zone.Battlefield);
                put(CastCheck.Vanilla("Their Trick", "{U}", ["Instant"]), 1, Zone.Hand);
                foreach (var spare in SpareSpells())
                    put(spare, 1, Zone.Hand);
                game.Emit(new TurnBegan(3, opponent));
                game.Emit(new StepBegan(Step.Main1, opponent));
                var offers = game.LegalActions(opponent).OfType<CastSpell>().Where(x => x.Alternative == -1 && game.State.Object(x.Card) is { Zone: Zone.Hand }).ToList();
                var fitting = offers.FirstOrDefault(x => theirs.Spell is not ObjectSelector { Filter: { } filter } || Filters.Matches(game.State, filter with { Zone = null }, game.State.Object(x.Card) with { Zone = Zone.Stack }, source.Controller, id));
                if (fitting is null)
                    return false;
                game.Take(fitting, opponent);
                return true;
            }
            case SpellCastEvent { Caster: null or PlayerSelector { Kind: PlayerKind.You or PlayerKind.AnyPlayer or PlayerKind.EachPlayer or PlayerKind.Players } } cast:
            {
                // "That targets this creature", "that targets a creature you control": a spell aimed at this.
                if (cast.Spell is ObjectSelector { Filter.With: { } with } && with.Any(x => x is Targeting) && source is { Zone: Zone.Battlefield })
                {
                    Positions.Aim(game, put, TargetRef.Of(id), you);
                    return true;
                }
                bool Fits(CastSpell x) => cast.Spell is not ObjectSelector { Filter: { } filter } || Filters.Matches(game.State, filter with { Zone = null }, game.State.Object(x.Card) with { Zone = Zone.Stack }, source.Controller, id);
                List<CastSpell> Offers() => game.LegalActions(you).OfType<CastSpell>().Where(x => x.Alternative == -1 && game.State.Object(x.Card) is { Zone: Zone.Hand }).ToList();
                var fitting = Offers().FirstOrDefault(Fits);
                // None in hand fits ("a spell with mana value 3 or less", "a noncreature spell"): cheap spells of each kind to cast.
                if (fitting is null)
                {
                    foreach (var spare in SpareSpells())
                        put(spare, 0, Zone.Hand);
                    fitting = Offers().FirstOrDefault(Fits);
                }
                if (fitting is null)
                    return false;
                game.Take(fitting, you);
                return true;
            }
            case EffectEvent { Effect: Draw }:
                game.Draw(you, 1);
                game.Draw(opponent, 1);
                return true;
            case EffectEvent { Effect: Discard }:
            case PlayerEvent { Event: "DiscardsACard" or "DiscardsOneOrMoreCards" }:
                foreach (var player in new[] { you, opponent })
                    if (game.State.Player(player).ZoneList(Zone.Hand) is { Count: > 0 } hand)
                        game.Discard(player, hand[^1]);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Other ways for the event of a trigger to come about, one after another in the same game: where the first thing that fits the event is
    /// not what the trigger or its condition asks for ("if it had a counter on it", "if it was a Human", "a spell that targets …").
    /// </summary>
    static IEnumerable<Action> Ways(Event trigger, Game game, ObjectId id, Func<CardDefinition, int, Zone, ObjectId> put)
    {
        PlayerId you = new(0), opponent = new(1);
        PlayerId[] both = [you, opponent];
        ObjectId? One(PlayerId of) => game.State.Battlefield.Where(x => x.Id != id && x.Controller == of && Characteristics.Of(game.State, x).IsCreature).OrderByDescending(x => x.Counters?.Count ?? 0).FirstOrDefault()?.Id;
        List<ObjectId> Subjects(Selector of) =>
            of is null or Self ? [id]
            : of is ObjectSelector { Quantifier: Quantifier.Attached } ? game.State.Object(id)?.AttachedTo is { } bearer ? [bearer] : []
            : of is ObjectSelector { Filter: var filter } && game.State.Object(id) is { } source
                ? game.State.Battlefield.Where(x => x.Id != id && Filters.Matches(game.State, filter is null ? null : filter with { Zone = null }, x, source.Controller, id)).OrderByDescending(x => x.Counters?.Count ?? 0).Select(x => x.Id).Take(12).ToList()
            : [];
        void From(CardDefinition card, int whose, Zone zone)
        {
            var thing = put(card, whose, zone);
            game.MoveToZone(thing, Zone.Battlefield, new PlayerId(whose));
        }

        var said = trigger is EitherEvent ? "" : string.Join("|", (trigger as ObjectEvent)?.Events ?? []);
        switch (trigger)
        {
            case EitherEvent either:
                foreach (var part in MTGRulesIR.Lowering.NodeWalker.Nodes(either).OfType<Event>().Where(x => x is not EitherEvent).Distinct())
                {
                    yield return () => Happen(part, game, id, put);
                    foreach (var way in Ways(part, game, id, put))
                        yield return way;
                }
                break;
            case SpellCastEvent:
            {
                foreach (var by in both)
                {
                    foreach (var at in new[] { game.State.Object(id) is { Zone: Zone.Battlefield } ? id : null, One(you), One(opponent) })
                        foreach (var spell in new[] { "Giant Growth", "Holy Strength" })
                            if (at is { } it)
                                yield return () => Positions.Aim(game, put, TargetRef.Of(it), by, spell);
                    // Cast for nothing, from somewhere else, of every color and type of creature, legendary, with {X}.
                    foreach (var (card, from) in CastSpells())
                        yield return () =>
                        {
                            var spell = put(card, by.Value, from);
                            if (from == Zone.Hand)
                                foreach (var color in Colors.All)
                                    game.Emit(new ManaAdded(by, color, 4));
                            game.Emit(new PriorityGiven(by));
                            if (from == Zone.Hand && game.LegalActions(by).OfType<CastSpell>().LastOrDefault(x => x.Card == spell) is { } offer)
                                game.Take(offer, by);
                            else
                            {
                                game.MoveToZone(spell, Zone.Stack, by);
                                game.Emit(new SpellCast(new StackItem(game.State.NextStackId, by, spell, StackKind.Spell, [], [], Spell: spell)));
                            }
                            game.Emit(new PoolEmptied(by));
                        };
                }
                break;
            }
            // You attack (with everything, with one alone), you are attacked; a player gains or loses life; a counter is the last to go; it is turned face up.
            case PlayerEvent { Event: "Attacks" or "AttackedWith" or "AttacksYou" or "IsAttacked" } or PlayerAction { Action: "Attacks" or "AttackedWith" or "AttacksYou" or "IsAttacked" }:
            case ObjectEvent when said.Contains("Attacks"):
                foreach (var by in both)
                    foreach (var alone in new[] { false, true })
                        yield return () =>
                        {
                            var able = game.State.Battlefield.Where(x => x.Controller == by && !x.IsToken && Characteristics.Of(game.State, x).IsCreature).OrderBy(x => x.Id == id ? 0 : 1).ThenByDescending(x => x.Card.ManaCost.ManaValue).Select(x => x.Id).Take(alone ? 1 : 30).ToImmutableList();
                            if (able.Count == 0)
                                return;
                            if (game.State.ActivePlayer != by)
                                game.Emit(new TurnBegan(game.State.Turn + 1, by));
                            game.Emit(new StepBegan(Step.DeclareAttackers, by));
                            game.Emit(new AttackersDeclared(by, able, able.ToImmutableDictionary(x => x, _ => TargetRef.Of(by == you ? opponent : you))));
                            game.CheckStateAndTriggers();
                            game.ResolveStack();
                            game.Emit(new StepBegan(Step.DeclareBlockers, by));
                            game.Emit(new BlockersDeclared(by == you ? opponent : you, []));
                        };
                break;
            case PlayerEvent { Event: "GainsLife" or "LosesLife" } or PlayerAction { Action: "GainsLife" or "LosesLife" }:
                foreach (var who in both)
                    foreach (var by in new[] { 2, -2 })
                        yield return () => game.Emit(new LifeChanged(who, by, "set up"));
                break;
            case NamedEvent { Kind: "LastCounterRemoved" }:
                foreach (var (kind, many) in game.State.Object(id)?.CounterMap.Where(x => x.Value > 0).Select(x => (x.Key, x.Value)).ToList() ?? [])
                    yield return () => game.Emit(new CountersChanged(id, kind, -many));
                break;
            case ObjectEvent when said == "IsTurnedFaceUp":
                yield return () =>
                {
                    game.Emit(new TurnedFace(id, true));
                    game.Emit(new TurnedFace(id, false));
                };
                break;
            case ObjectEvent { Events: [var name, ..] } objects when name is "BecomesTarget" or "BecomesTheTarget":
                foreach (var at in Subjects(objects.Subject).Take(3).ToList())
                    foreach (var by in both)
                    {
                        foreach (var spell in new[] { "Giant Growth", "Holy Strength" })
                            yield return () => Positions.Aim(game, put, TargetRef.Of(at), by, spell);
                        yield return () => Positions.Point(game, TargetRef.Of(at), by);
                    }
                break;
            case ObjectEvent objects when said.Contains("EntersTheBattlefield") || said == "Enters":
                foreach (var whose in new[] { 0, 1 })
                {
                    foreach (var spare in SpareSubjects().Concat([CastCheck.Vanilla("Spare Giant", "{6}{G}{W}", ["Creature"], 8, 8), CastCheck.Basic("Forest"), CastCheck.Basic("Island")]))
                        foreach (var zone in new[] { Zone.Hand, Zone.Graveyard, Zone.Exile })
                            yield return () => From(spare, whose, zone);
                }
                break;
            case ObjectEvent objects when said.Contains("Dies") || said.Contains("LeavesTheBattlefield") || said.Contains("IsPutIntoAGraveyardFromTheBattlefield"):
                foreach (var subject in Subjects(objects.Subject))
                    yield return () =>
                    {
                        if (game.State.Object(subject) is { Zone: Zone.Battlefield, Owner: var owner })
                            game.MoveToZone(subject, Zone.Graveyard, owner);
                    };
                break;
            case ObjectEvent objects when said.Contains("Damage"):
                // To a creature, to a planeswalker, and each creature that fits to a player.
                foreach (var subject in Subjects(objects.Subject))
                    foreach (var at in new TargetRef?[] { TargetRef.Of(opponent), TargetRef.Of(you), One(opponent) is { } foe ? TargetRef.Of(foe) : null })
                        if (at is { } hit)
                            yield return () => game.DealDamage(subject, hit, 2, said.Contains("Combat"));
                break;
            case EffectEvent { Effect: DealDamage }:
                // The permanent and others, each to each: creatures of the types and colors its text names among them ("kin").
                foreach (var other in game.State.Battlefield.Where(x => x.Id != id && Characteristics.Of(game.State, x).IsCreature).Select(x => x.Id).OrderByDescending(x => x.Value).ToList())
                {
                    if (game.State.Object(id) is { Zone: Zone.Battlefield })
                        yield return () => game.DealDamage(id, TargetRef.Of(other), 1, true);
                    yield return () => game.DealDamage(other, TargetRef.Of(you), 1, true);
                    if (game.State.Object(id) is { Zone: Zone.Battlefield } it && Characteristics.Of(game.State, it).IsCreature)
                        yield return () => game.DealDamage(other, TargetRef.Of(id), 1, true);
                }
                break;
            case EffectEvent { Effect: Sacrifice }:
            case PlayerAction { Action: "Sacrifice" or "Sacrifices" }:
                foreach (var by in both)
                    foreach (var given in game.State.Battlefield.Where(x => x.Controller == by && x.Id != id && !x.Card.IsLand).OrderBy(x => x.Card.Types.Count).Select(x => x.Id).Take(25).ToList())
                        yield return () =>
                        {
                            if (game.State.Object(given) is { Zone: Zone.Battlefield })
                                game.Sacrifice(by, given);
                        };
                break;
            case EffectEvent { Effect: PutCounters }:
                foreach (var at in new[] { One(you), One(opponent) })
                    if (at is { } it)
                        yield return () => game.Emit(new CountersChanged(it, "+1/+1", 2) { By = you });
                break;
            case PhaseEvent { At: { } at } when Conditions.StepOf(at.Phase) is { } step:
                foreach (var whose in both)
                    yield return () =>
                    {
                        if (game.State.ActivePlayer != whose)
                            game.Emit(new TurnBegan(game.State.Turn + 1, whose));
                        game.Emit(new StepBegan(step, whose));
                    };
                break;
            case PlayerAction { Action: "Activate" }:
                foreach (var it in game.State.Battlefield.Where(x => x.Controller == opponent && x.Card.Name == "Merfolk Looter").Select(x => x.Id).Take(1).ToList())
                    yield return () =>
                    {
                        game.Emit(new TurnBegan(game.State.Turn + 1, opponent));
                        game.Emit(new StepBegan(Step.Main1, opponent));
                        game.Emit(new SummoningSicknessCleared(opponent));
                        game.Emit(new PriorityGiven(opponent));
                        if (game.LegalActions(opponent).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == it) is { } offer)
                            game.Take(offer, opponent);
                    };
                break;
            case CombatEncounterEvent encounter:
                // A flying artifact creature of every color on the other side, each way round.
                foreach (var subject in Subjects(encounter.Subject).Take(3))
                    foreach (var blocks in new[] { true, false })
                        yield return () =>
                        {
                            if (game.State.Object(subject) is not { Zone: Zone.Battlefield } thing)
                                return;
                            var flies = blocks || Characteristics.Of(game.State, thing).HasKeyword("Flying");
                            var other = put(CastCheck.Vanilla("Chimera", "{W}{U}{B}{R}{G}", ["Artifact", "Creature"], 1, 1) with
                            {
                                Subtypes = ["Wall", "Goblin", "Human"], Keywords = flies ? ["Flying"] : [], Abilities = flies ? [new KeywordLine([new KeywordInstance("Flying")])] : [],
                            }, thing.Controller == you ? 1 : 0, Zone.Battlefield);
                            var (attacker, blocker) = blocks ? (other, subject) : (subject, other);
                            var (attacks, defends) = blocks ? (thing.Controller == you ? opponent : you, thing.Controller) : (thing.Controller, thing.Controller == you ? opponent : you);
                            if (game.State.ActivePlayer != attacks)
                                game.Emit(new TurnBegan(game.State.Turn + 1, attacks));
                            game.Emit(new StepBegan(Step.DeclareAttackers, attacks));
                            game.Emit(new AttackersDeclared(attacks, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(defends))));
                            game.Emit(new StepBegan(Step.DeclareBlockers, attacks));
                            game.Emit(new BlockersDeclared(defends, [(blocker, attacker)]));
                        };
                break;
        }
    }

    /// <summary>Spells for a cast trigger to find what it asks for: of every color, of many creature types and legendary, with {X}, of each kind, and where they are cast from.</summary>
    static IEnumerable<(CardDefinition Card, Zone From)> CastSpells()
    {
        var legend = SpareSubjects().First(x => x.Name == "Spare Legend") with { Name = "Every Creature", ManaCost = ManaCost.Parse("{W}{U}{B}{R}{G}"), Types = ["Artifact", "Creature"], Keywords = ["Flying"], Abilities = [new KeywordLine([new KeywordInstance("Flying")])] };
        var gold = CastCheck.Vanilla("Gold Instant", "{W}{U}", ["Instant"]);
        foreach (var zone in new[] { Zone.Hand, Zone.Exile, Zone.Graveyard, Zone.Library })
        {
            yield return (legend, zone);
            yield return (legend with { Name = "Plain Creature", Supertypes = [] }, zone);
            yield return (gold, zone);
        }
        yield return (CastCheck.Vanilla("X Creature", "{X}{G}", ["Creature"], 2, 2), Zone.Hand);
        yield return (CastCheck.Vanilla("X Sorcery", "{X}{R}", ["Sorcery"]), Zone.Hand);
        yield return (CastCheck.Vanilla("Spare Equipment", "{1}", ["Artifact"]) with { Subtypes = ["Equipment"] }, Zone.Hand);
        foreach (var name in new[] { "Burst Lightning", "Bonecrusher Giant", "Boros Charm", "Sol Ring" })
            if (Positions.Known.FirstOrDefault(x => x.Key == name || x.Key.StartsWith(name + " // ")).Value is { } real)
                yield return (real, Zone.Hand);
    }

    /// <summary>Permanents for a trigger about one the board has none of: a plain creature, and a legendary one of many creature types and mana value 5.</summary>
    static IEnumerable<CardDefinition> SpareSubjects() =>
    [
        CastCheck.Vanilla("Spare Creature", "{G}", ["Creature"], 1, 1),
        CastCheck.Vanilla("Spare Legend", "{4}{G}", ["Creature"], 2, 2) with
        {
            Supertypes = ["Legendary"],
            Subtypes = ["Human", "Rogue", "Wizard", "Artificer", "Warrior", "Shaman", "Soldier", "Ninja", "Knight", "Cleric", "Elf", "Goblin", "Zombie", "Vampire", "Spirit", "Dragon", "Angel", "Merfolk", "Beast", "Dwarf"],
        },
        CastCheck.Vanilla("Spare Artifact", "{1}", ["Artifact"]),
        CastCheck.Vanilla("Spare Enchantment", "{W}", ["Enchantment"]),
    ];

    /// <summary>Cheap spells of each kind, one colorless, for a cast trigger whose spell the board's cards don't fit.</summary>
    static IEnumerable<CardDefinition> SpareSpells() =>
    [
        CastCheck.Vanilla("Spare Instant", "{R}", ["Instant"]),
        CastCheck.Vanilla("Spare Sorcery", "{B}", ["Sorcery"]),
        CastCheck.Vanilla("Spare Creature", "{G}", ["Creature"], 1, 1),
        CastCheck.Vanilla("Spare Artifact", "{1}", ["Artifact"]),
        CastCheck.Vanilla("Spare Enchantment", "{W}", ["Enchantment"]),
        CastCheck.Vanilla("Spare Big Spell", "{4}{U}", ["Sorcery"]),
    ];

    /// <summary>
    /// A block with <paramref name="subject"/> in it: it blocks a creature of the other player's that attacks, or it
    /// attacks and a creature of the other player's blocks it.
    /// </summary>
    static bool Block(Game game, ObjectId subject, bool blocks)
    {
        if (game.State.Object(subject) is not { } thing)
            return false;
        if (game.State.Battlefield.FirstOrDefault(x => x.Controller != thing.Controller && !x.IsToken && !x.Tapped && Characteristics.Of(game.State, x).IsCreature) is not { } other)
            return false;
        var (attacker, blocker) = blocks ? (other, thing) : (thing, other);
        game.Emit(new StepBegan(Step.DeclareAttackers, attacker.Controller));
        game.Emit(new AttackersDeclared(attacker.Controller, [attacker.Id], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker.Id, TargetRef.Of(blocker.Controller))));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.Emit(new StepBegan(Step.DeclareBlockers, attacker.Controller));
        game.Emit(new BlockersDeclared(blocker.Controller, [(blocker.Id, attacker.Id)]));
        return true;
    }

    /// <summary>Something for a trigger to be about: the permanent itself, a permanent its subject fits, or a player.</summary>
    internal static TargetRef? SubjectOf(Event trigger, Game game, ObjectId id)
    {
        var you = new PlayerId(0);
        var opponent = new PlayerId(1);
        switch (trigger)
        {
            case ObjectEvent { Events: var events } when events.Any(x => x.Contains("ToAPlayer") || x.Contains("ToAnOpponent")):
                return TargetRef.Of(opponent);
            case ObjectEvent { Events: var events } when events.Any(x => x.Contains("ToYou")):
                return TargetRef.Of(you);
            case ObjectEvent { Subject: ObjectSelector selector }:
            {
                var source = game.State.Object(id);
                var fits = game.State.Battlefield.Where(x => x.Id != id).OrderBy(x => x.Controller == you ? 0 : 1)
                    .FirstOrDefault(x => Filters.Matches(game.State, selector.Filter is null ? null : selector.Filter with { Zone = null }, x, source.Controller, id));
                return TargetRef.Of(fits?.Id ?? id);
            }
            case ObjectEvent:
                return TargetRef.Of(id);
            case PlayerEvent { Player: PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents } }:
            case PlayerAction { Player: PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents } }:
                return TargetRef.Of(opponent);
            case PlayerEvent or PlayerAction or PhaseEvent:
                return TargetRef.Of(you);
            default:
                return null;
        }
    }
}
