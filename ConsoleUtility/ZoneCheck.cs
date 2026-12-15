using System.Collections.Immutable;
using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace ConsoleUtility;

/// <summary>
/// The abilities a card has away from the battlefield (cycling, channel and the like from the hand; unearth, embalm, scavenge
/// and the like from the graveyard), which neither castcheck nor abilitycheck reaches. Each executable card is put into its
/// owner's hand, then into their graveyard, on castcheck's board in their main phase; each ability offered there is activated
/// and resolved. What threw, what changed nothing, and what did a different amount from its text (AmountCheck).
/// </summary>
static class ZoneCheck
{
    public static void Run(string rulesPath, string outPath)
    {
        var cards = File.ReadLines(rulesPath)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(IrJson.Deserialize<CardRules>)
            .Where(card => card.AllLines.All(line => line.EngineClosed && !line.Abilities.SelectMany(InterpreterSupport.Unsupported).Any()))
            .Select(CardDefinition.From)
            .Where(x => x.Types.Count > 0)
            .ToList();
        var you = new PlayerId(0);
        List<string> threw = [], idle = [], amounts = [];
        var activated = 0;
        var castFrom = 0;
        var inCombat = 0;
        List<string> notCast = [];
        // Cards with a keyword that works from the hand or graveyard but offered nothing there (the board may lack what it needs).
        string[] zoneKeywords = ["Cycling", "Typecycling", "Landcycling", "Channel", "Unearth", "Embalm", "Eternalize", "Scavenge", "Encore", "Ninjutsu", "Bloodrush", "Transmute", "Forecast", "Reinforce", "Flashback", "Retrace", "Jump-start", "Aftermath", "Escape", "Disturb", "Harmonize", "Mayhem", "Recover", "Craft"];
        var unoffered = new Dictionary<string, List<string>>();
        var judged = 0;
        var byZone = new Dictionary<Zone, int>();

        // In combat: the declare-blockers step with an unblocked attacker (what ninjutsu needs).
        (Game Game, ObjectId Id) Staged(CardDefinition card, Zone zone, bool combat = false)
        {
            var (game, put) = CastCheck.Board();
            var id = put(card, 0, zone);
            game.Emit(new SummoningSicknessCleared(you));
            game.Emit(new SummoningSicknessCleared(new PlayerId(1)));
            game.Emit(new TurnBegan(2, you));
            game.Emit(new StepBegan(Step.Main1, you));
            if (combat)
            {
                var attacker = game.State.Objects.Values.First(x => x.Zone == Zone.Battlefield && x.Controller == you && x.Card.Name == "Bears").Id;
                game.Emit(new StepBegan(Step.DeclareAttackers, you));
                game.Emit(new AttackersDeclared(you, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(new PlayerId(1)))));
                game.Emit(new StepBegan(Step.DeclareBlockers, you));
                game.Emit(new BlockersDeclared(new PlayerId(1), []));
            }
            return (game, id);
        }

        for (var n = 0; n < cards.Count; n++)
        {
            var card = cards[n];
            if (n % 2000 == 0)
                Console.Error.WriteLine($"{n:N0} cards");
            foreach (var (zone, combat) in new[] { (Zone.Hand, false), (Zone.Graveyard, false), (Zone.Hand, true) })
            {
                if (combat && !card.Keywords.Contains("Ninjutsu"))
                    continue;
                int offered;
                int casts;
                try
                {
                    var (first, firstId) = Staged(card, zone, combat);
                    offered = first.LegalActions(you).OfType<ActivateAbility>().Count(x => x.Source == firstId);
                    // Cast from the graveyard (flashback, escape, retrace, jump-start, aftermath, disturb, …).
                    casts = zone == Zone.Graveyard ? first.LegalActions(you).OfType<CastSpell>().Count(x => x.Card == firstId) : 0;
                    if (combat)
                        inCombat += offered;
                    if (combat && offered == 0)
                        (unoffered.TryGetValue("Ninjutsu", out var ninjas) ? ninjas : unoffered["Ninjutsu"] = []).Add(card.Name);
                    if (zone == Zone.Graveyard && offered + casts == 0)
                    {
                        var (inHand, handId) = Staged(card, Zone.Hand);
                        if (!inHand.LegalActions(you).OfType<ActivateAbility>().Any(x => x.Source == handId))
                            foreach (var keyword in zoneKeywords.Where(k => k != "Ninjutsu" && card.Keywords.Contains(k) || card.Back?.Keywords.Contains(k) == true))
                                (unoffered.TryGetValue(keyword, out var named) ? named : unoffered[keyword] = []).Add(card.Name);
                    }
                }
                catch (Exception ex)
                {
                    threw.Add($"{card.Name} [{zone}]: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]}");
                    continue;
                }
                for (var which = 0; which < casts; which++)
                {
                    var what = $"{card.Name} [cast from {zone}]";
                    try
                    {
                        var (game, id) = Staged(card, zone);
                        if (game.LegalActions(you).OfType<CastSpell>().Where(x => x.Card == id).ElementAtOrDefault(which) is not { } cast)
                            continue;
                        what = $"{card.Name} [cast from {zone}, way {cast.Alternative}]";
                        var from = game.Log.Count;
                        game.Take(cast, you);
                        var spell = game.Log.Skip(from).OfType<SpellCast>().LastOrDefault(x => x.Item.Spell == id)?.Item;
                        if (spell is null)
                        {
                            notCast.Add(what);
                            continue;
                        }
                        var before = AmountCheck.Snapshot(game.State);
                        var resolving = game.Log.Count;
                        game.ResolveStack();
                        castFrom++;
                        if (!card.IsPermanentCard && !game.Log.Skip(resolving).Any(x => x is not (ResolutionBegan or Resolved or PriorityGiven or Passed or ModesChosen or MTGEngine.Core.ChoiceMade or ChoiceRecorded) && !(x is ZoneMoved moved && moved.Object == id)))
                            idle.Add(what);
                        if (!card.IsPermanentCard && !game.Log.Skip(from).OfType<SpellCopied>().Any() && AmountCheck.Differences(game.State, spell, game.Log.Skip(resolving).ToList(), before) is { } differ)
                        {
                            judged++;
                            if (differ.Count > 0)
                                amounts.Add($"{what}: {string.Join("; ", differ)}");
                        }
                    }
                    catch (Exception ex)
                    {
                        var at = ex.StackTrace?.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Contains("MTGEngine.Core") || x.Contains("ConsoleUtility")) ?? "";
                        threw.Add($"{what}: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]} {at}");
                    }
                }
                for (var which = 0; which < offered; which++)
                {
                    var what = $"{card.Name} [{zone}]";
                    try
                    {
                        var (game, id) = Staged(card, zone, combat);
                        if (game.LegalActions(you).OfType<ActivateAbility>().Where(x => x.Source == id).ElementAtOrDefault(which) is not { } action)
                            continue;
                        what = $"{card.Name} [{zone}{(combat ? " in combat" : "")}: {action.Text}]";
                        var from = game.Log.Count;
                        game.Take(action, you);
                        var item = game.State.Stack is [var only] && only.Source == id && only.Spell is null ? only : null;
                        var before = AmountCheck.Snapshot(game.State);
                        var resolving = game.Log.Count;
                        game.ResolveStack();
                        activated++;
                        byZone[zone] = byZone.GetValueOrDefault(zone) + 1;
                        var log = game.Log.Skip(from).ToList();
                        var began = log.FindIndex(x => x is ResolutionBegan);
                        // Resolved without anything happening but the bookkeeping (a cost paid before that doesn't count).
                        if (began >= 0 && !log.Skip(began + 1).Any(x => x is not (ResolutionBegan or Resolved or PriorityGiven or Passed or ModesChosen or MTGEngine.Core.ChoiceMade or EffectSkipped)))
                            idle.Add(what);
                        if (item is not null && AmountCheck.Differences(game.State, item, game.Log.Skip(resolving).ToList(), before) is { } differ)
                        {
                            judged++;
                            if (differ.Count > 0)
                                amounts.Add($"{what}: {string.Join("; ", differ)}");
                        }
                    }
                    catch (Exception ex)
                    {
                        var at = ex.StackTrace?.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Contains("MTGEngine.Core") || x.Contains("ConsoleUtility")) ?? "";
                        threw.Add($"{what}: {ex.GetType().Name} {ex.Message[..Math.Min(160, ex.Message.Length)]} {at}");
                    }
                }
            }
        }

        List<string> lines =
        [
            $"{cards.Count:N0} executable cards: {activated:N0} abilities activated away from the battlefield ({byZone.GetValueOrDefault(Zone.Hand):N0} from the hand, {byZone.GetValueOrDefault(Zone.Graveyard):N0} from the graveyard, {inCombat:N0} of them from the hand in combat), {castFrom:N0} spells cast from the graveyard ({notCast.Count:N0} offered but not cast), {idle.Count:N0} changed nothing, {amounts.Count:N0} of {judged:N0} judged differ in amount, {threw.Count:N0} threw",
            "",
            "Threw:",
            .. threw.Select(x => "  " + x),
            "",
            "Zone keywords never offered (keyword: cards):",
            .. unoffered.OrderByDescending(x => x.Value.Count).Select(x => $"  {x.Key} ({x.Value.Count}): {string.Join("; ", x.Value)}"),
            "",
            "Offered from the graveyard but not cast:",
            .. notCast.Select(x => "  " + x),
            "",
            "Amounts that differ from the text:",
            .. amounts.Select(x => "  " + x),
            "",
            "Changed nothing:",
            .. idle.Select(x => "  " + x),
        ];
        Console.WriteLine(lines[0]);
        if (outPath is not null)
            File.WriteAllLines(outPath, lines);
    }
}
