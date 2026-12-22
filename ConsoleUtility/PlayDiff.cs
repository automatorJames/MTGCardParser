using System.Collections.Immutable;
using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace ConsoleUtility;

/// <summary>
/// <c>playdiff triples.jsonl out.txt</c>: whether two records of a card play alike. Three rows a case: the card with the one record of a
/// line, with the other, and without the line. Each is played the same way (cast, its triggers set off, its abilities activated, then turns
/// with attacks and blocks; by several policies), and the whole visible state is compared after each step.
/// <para>
/// A case is "different" with the first thing that differs, "same" where the two agree and the line itself made a difference, and
/// "unreached" where the card did the same without the line: that says nothing about the records.
/// </para>
/// </summary>
static class PlayDiff
{
    static readonly string[] _policies = [null, "frugal", "ownside", "lastmode", "theirno", Late];

    /// <summary>The eager policy on a board where the conditions cards ask for hold: low life, a full graveyard, a creature of power 5, a permanent gone and a land come this turn.</summary>
    const string Late = "late";

    /// <summary>The policy's choices, and attacks and blocks wherever they may be made (not by the frugal).</summary>
    sealed class Player(string policy) : IDecisionMaker
    {
        readonly CastCheck.EagerAgent _eager = new(policy);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseAttackers attack when policy != "frugal" && attack.Defenders.Count > 0 => new DecisionResponse(Attacks: attack.Candidates
                .Select(x => (x, Defender: attack.LegalAttacks is null ? attack.Defenders[0] : attack.LegalAttacks.Where(a => a.Attacker == x).Select(a => a.Defender).FirstOrDefault()))
                .Where(x => attack.LegalAttacks is null || attack.LegalAttacks.Contains((x.x, x.Defender))).ToImmutableList()),
            ChooseBlockers block when policy != "frugal" => new DecisionResponse(Blocks: block.LegalBlocks.GroupBy(x => x.Blocker).Select((x, i) => x.ElementAt(i % x.Count())).ToImmutableList()),
            _ => _eager.Decide(state, decision),
        };
    }

    public static void Run(string triplesPath, string outPath)
    {
        var cards = File.ReadLines(triplesPath).Where(x => !string.IsNullOrWhiteSpace(x)).ToList().AsParallel().AsOrdered()
            .Select(x => CardDefinition.From(IrJson.Deserialize<CardRules>(x))).ToList();
        var results = Enumerable.Range(0, cards.Count / 3).AsParallel().AsOrdered().Select(i => $"{cards[3 * i].Name}\t{Case(cards[3 * i], cards[3 * i + 1], cards[3 * i + 2])}").ToList();
        File.WriteAllLines(outPath, results);
        Console.WriteLine(string.Join(", ", results.GroupBy(x => x.Split('\t')[1]).Select(x => $"{x.Count()} {x.Key}")));
    }

    static string Case(CardDefinition one, CardDefinition other, CardDefinition without)
    {
        var reached = 0;
        foreach (var policy in _policies)
        {
            List<List<string>> a = Plays(one, policy), b = Plays(other, policy), c = Plays(without, policy);
            for (var play = 0; play < Math.Max(a.Count, b.Count); play++)
            {
                List<string> x = a.ElementAtOrDefault(play) ?? [], y = b.ElementAtOrDefault(play) ?? [], z = c.ElementAtOrDefault(play) ?? [];
                if (FirstDifference(x, y) is { } differs)
                    return $"different\t{policy ?? "eager"}\t{differs}";
                if (FirstDifference(x, z) is not null)
                    reached++;
            }
        }
        return reached > 0 ? $"same\t{reached} plays reach it" : "unreached\t";
    }

    static string FirstDifference(List<string> a, List<string> b)
    {
        for (var i = 0; i < Math.Max(a.Count, b.Count); i++)
            if (a.ElementAtOrDefault(i) != b.ElementAtOrDefault(i))
            {
                string[] x = (a.ElementAtOrDefault(i) ?? "(nothing)").Split('\n'), y = (b.ElementAtOrDefault(i) ?? "(nothing)").Split('\n');
                return $"{x[0]}: {string.Join(" & ", x.Except(y).Take(3))} <> {string.Join(" & ", y.Except(x).Take(3))}";
            }
        return null;
    }

    /// <summary>The card played each way it can be, every play on a board of its own, as the state after each step.</summary>
    static List<List<string>> Plays(CardDefinition card, string policy)
    {
        List<List<string>> plays = [Play(card, policy, Zone.Hand, null)];
        if (!card.IsPermanentCard)
            return plays;
        plays.Add(Play(card, policy, Zone.Battlefield, null));
        for (var index = 0; index < card.Abilities.Count; index++)
            if (Inner(card.Abilities[index]) is TriggeredAbility)
                plays.Add(Play(card, policy, Zone.Battlefield, index));
        return plays;
    }

    static Ability Inner(Ability ability) => ability switch
    {
        LabeledAbility labeled => Inner(labeled.Ability),
        FlavorAbility flavor => Inner(flavor.Ability),
        _ => ability,
    };

    static List<string> Play(CardDefinition card, string policy, Zone from, int? trigger)
    {
        List<string> steps = [];
        try
        {
            PlayerId you = new(0), opponent = new(1);
            var (game, put) = CastCheck.Board(null, [new Player(policy is "theirno" or Late ? null : policy), new Player(policy == "theirno" ? "frugal" : null)]);
            void Note(string step) => steps.Add(step + "\n" + State(game.State));
            var id = put(card, 0, from);
            if (from == Zone.Battlefield && (card.Subtypes.Contains("Aura") || card.Subtypes.Contains("Equipment"))
                && game.State.Battlefield.FirstOrDefault(x => x.Controller == you && x.Id != id && Characteristics.Of(game.State, x).IsCreature) is { } wearer)
                game.Emit(new Attached(id, wearer.Id));
            game.Emit(new SummoningSicknessCleared(you));
            game.Emit(new SummoningSicknessCleared(opponent));
            game.Emit(new TurnBegan(2, you));
            game.Emit(new StepBegan(Step.Main1, you));
            if (policy == Late)
            {
                game.Emit(new LifeChanged(you, -16, "staged"));
                foreach (var (name, cost, type) in new[] { ("Ruse", "{U}", "Instant"), ("Rite", "{B}", "Sorcery"), ("Lesson", "{G}", "Sorcery"), ("Walker", "{3}", "Planeswalker") })
                    put(CastCheck.Vanilla(name, cost, [type]), 0, Zone.Graveyard);
                put(CastCheck.Vanilla("Giant", "{4}{G}", ["Creature"], 5, 5), 0, Zone.Battlefield);
                game.MoveToZone(put(CastCheck.Vanilla("Gone", "{1}{B}", ["Creature"], 1, 1), 0, Zone.Battlefield), Zone.Graveyard, you);
                game.MoveToZone(put(CastCheck.Vanilla("Their Gone", "{1}{B}", ["Creature"], 1, 1), 1, Zone.Battlefield), Zone.Graveyard, opponent);
                put(CastCheck.Basic("Mountain"), 0, Zone.Battlefield);
                game.Emit(new SummoningSicknessCleared(you));
            }
            if (from == Zone.Hand && !card.IsLand)
            {
                var offer = game.LegalActions(you).OfType<CastSpell>().Where(x => x.Card == id).OrderBy(x => x.Alternative == -1 ? 0 : 1).FirstOrDefault();
                Note("offered " + (offer is not null));
                if (offer is null)
                    return steps;
                game.Take(offer, you);
                Note("cast");
            }
            game.CheckStateAndTriggers();
            game.ResolveStack();
            game.CheckStateAndTriggers();
            Note("resolved");
            if (trigger is { } index && Inner(card.Abilities[index]) is TriggeredAbility triggered)
            {
                if (game.State.Object(id) is not { Zone: Zone.Battlefield })
                    return steps;
                if (!AbilityCheck.Happen(triggered.Trigger, game, id, put))
                    game.ForceTrigger(id, triggered, index, AbilityCheck.SubjectOf(triggered.Trigger, game, id), 2);
                game.CheckStateAndTriggers();
                game.ResolveStack();
                game.CheckStateAndTriggers();
                Note("triggered");
            }
            else
                for (var which = 0; which < 6; which++)
                {
                    var offers = game.LegalActions(you).OfType<ActivateAbility>().Where(x => x.Source == id).ToList();
                    Note($"{offers.Count} abilities offered");
                    if (which >= offers.Count)
                        break;
                    game.Take(offers[which], you);
                    game.ResolveStack();
                    game.CheckStateAndTriggers();
                    Note($"activated {which}");
                }
            // The rest of the game: what lasts, what ends, what waits for a step.
            foreach (var (player, turn) in new[] { (opponent, "their turn"), (you, "your turn"), (opponent, "their second turn") })
            {
                if (game.State.Over)
                    break;
                game.PlayTurn(player);
                Note(turn);
            }
        }
        catch (Exception e)
        {
            steps.Add($"threw\n{e.GetType().Name} {e.Message}");
        }
        return steps;
    }

    static string State(GameState state)
    {
        List<string> said = [];
        foreach (var id in new[] { new PlayerId(0), new PlayerId(1) })
        {
            var player = state.Player(id);
            string Names(IEnumerable<ObjectId> of) => string.Join(",", of.Select(x => state.Object(x)).Select(x => x.Card.Name + (x.FaceDown ? " face down" : "") + Counters(x)).Order(StringComparer.Ordinal));
            said.Add($"{id} life {player.Life} poison {player.Poison} energy {player.Energy} lost {player.Lost} library {player.Library.Count}");
            said.Add($"{id} hand {Names(player.Hand)}");
            said.Add($"{id} graveyard {Names(player.Graveyard)}");
            said.Add($"{id} exile {Names(player.Exile)}");
        }
        foreach (var x in state.Battlefield)
        {
            var is_ = Characteristics.Of(state, x);
            static string All<T>(IEnumerable<T> of) => string.Join("/", (of ?? []).Select(y => $"{y}").Order(StringComparer.Ordinal));
            said.Add($"{x.Card.Name} {x.Id} of {x.Controller} {is_.Power}/{is_.Toughness} {All(is_.Colors)} {All(is_.Supertypes)} {All(is_.Types)} {All(is_.Subtypes)} [{All(is_.Keywords)}] [{All(is_.Restrictions)}]"
                + $"{(x.Tapped ? " tapped" : "")}{(x.FaceDown ? " face down" : "")}{(x.PhasedOut ? " phased out" : "")} damage {x.Damage}{Counters(x)} on {x.AttachedTo}{x.AttachedToPlayer}");
        }
        return string.Join("\n", said);
    }

    static string Counters(GameObject x) => x.Counters is { Count: > 0 } counters ? " with " + string.Join(",", counters.Where(c => c.Value != 0).OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Value} {c.Key}")) : "";
}
