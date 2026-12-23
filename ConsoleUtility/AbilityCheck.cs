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
    public static void Run(string rulesPath, string outPath, int every, string only = null)
    {
        var cards = File.ReadLines(rulesPath)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(IrJson.Deserialize<CardRules>)
            .Where(card => card.AllLines.All(line => line.EngineClosed && !line.Abilities.SelectMany(InterpreterSupport.Unsupported).Any()))
            .Select(CardDefinition.From)
            .Where(x => x.IsPermanentCard && x.Types.Count > 0)
            .Where((_, i) => i % Math.Max(1, every) == 0)
            .Where(x => only is null || x.Name.Equals(only, StringComparison.OrdinalIgnoreCase) || x.Name.StartsWith(only + " //", StringComparison.OrdinalIgnoreCase))
            .ToList();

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
            if (differ.Count > 0)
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
            return !log.Skip(began + 1).Any(x => x is not (ResolutionBegan or Resolved or PriorityGiven or Passed or ModesChosen or MTGEngine.Core.ChoiceMade or EffectSkipped));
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
            var ended = log.FindIndex(began, x => x is Resolved r && r.StackId == triggered.Item.Id);
            return !log.Skip(began + 1).Take((ended < 0 ? log.Count : ended) - began - 1).Any(x => x is not (ResolutionBegan or Resolved or PriorityGiven or Passed or ModesChosen or MTGEngine.Core.ChoiceMade or EffectSkipped));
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
                    if (only is not null)
                    {
                        Console.WriteLine($"-- trigger {index} ({(staged ? "staged" : "forced")}): {Describe(ability.Trigger)} -> {Describe(ability.Effect)}");
                        foreach (var evt in game.Log.Skip(from))
                            Console.WriteLine("   " + evt);
                    }
                    var key = $"{Describe(ability.Trigger)} -> {Describe(ability.Effect)}";
                    if (IdleTrigger(game, from, id, index) is not { } nothing)
                        Add(staged ? silent : unstacked, key, card.Name);
                    else if (nothing)
                        Add(idle, (staged ? "" : "(forced) ") + key, card.Name);
                }
                catch (Exception ex)
                {
                    threw.Add($"{card.Name} [trigger {index}]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]}");
                }
            }

            int offered;
            try
            {
                var (first, firstId) = Board(card);
                var offers = first.LegalActions(you).OfType<ActivateAbility>().Where(x => x.Source == firstId).ToList();
                offered = offers.Count;
                notOffered += card.Abilities.Count(x => x is ActivatedAbility) > offered ? 1 : 0;
                for (var i = 0; i < card.Abilities.Count; i++)
                    if (card.Abilities[i] is ActivatedAbility && !offers.Any(x => x.Index == i))
                        Add(withheld, first.WhyNotActivatable(firstId, i, you) ?? "(offered under another index)", card.Name);
            }
            catch (Exception ex)
            {
                threw.Add($"{card.Name} [board]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]}");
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
                    if (only is not null)
                    {
                        Console.WriteLine($"-- ability {which}: {action.Text}");
                        foreach (var evt in game.Log.Skip(from))
                            Console.WriteLine("   " + evt);
                    }
                    if (Idle(game, from) == true)
                        Add(idle, $"activated -> {action.Text}", card.Name);
                }
                catch (Exception ex)
                {
                    threw.Add($"{card.Name} [ability {which}]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]}");
                }
        }

        var lines = new List<string>
        {
            $"{cards.Count:N0} executable permanent cards: {triggers:N0} triggered abilities run, {activations:N0} activated abilities run ({notOffered:N0} cards with one not offered), {skips.Sum(x => x.Value.Count):N0} skips of {skips.Count:N0} kinds, {idle.Sum(x => x.Value.Count):N0} changed nothing, {unstacked.Sum(x => x.Value.Count) + silent.Sum(x => x.Value.Count):N0} triggers never reached the stack, {amounts.Count:N0} of {judged:N0} judged differ in amount, {threw.Count:N0} threw",
            "",
            "Threw:",
        };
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
            lines.Add("        " + string.Join("; ", names.Take(12)) + (names.Count > 12 ? "; …" : ""));
        }
        lines.Add("");
        lines.Add("Triggered abilities that resolved and changed nothing (trigger -> effect, then the cards):");
        foreach (var (kind, names) in idle.Where(x => !x.Key.StartsWith("activated")).OrderByDescending(x => x.Value.Count))
        {
            lines.Add($"  {names.Count,4}  {kind}");
            lines.Add("        " + string.Join("; ", names.Take(12)) + (names.Count > 12 ? "; …" : ""));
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
            lines.Add("        " + string.Join("; ", names.Take(12)) + (names.Count > 12 ? "; …" : ""));
        }
        lines.Add("");
        lines.Add("Triggered abilities their staged event did not set off (a filter the staging doesn't fit, a condition, no target):");
        foreach (var (kind, names) in silent.OrderByDescending(x => x.Value.Count))
        {
            lines.Add($"  {names.Count,4}  {kind}");
            lines.Add("        " + string.Join("; ", names.Take(12)) + (names.Count > 12 ? "; …" : ""));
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
                        game.Emit(new AttackersDeclared(thing.Controller, [subject]));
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
        game.Emit(new AttackersDeclared(attacker.Controller, [attacker.Id]));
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
