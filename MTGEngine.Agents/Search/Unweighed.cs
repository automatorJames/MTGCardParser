using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>A choice the rollouts' player makes on the way of a plan (what to sacrifice, X, yes or no), answered otherwise: the <paramref name="At"/>th one after the plan's action, if it is still the one <paramref name="Prompt"/> names.</summary>
public sealed record PlanAnswer(int At, string Prompt, DecisionResponse Response);

// What a search never weighs: the legal plays beside its plans, for an audit of what they would have been worth. Nothing here is used in play.
public sealed partial class SearchAgent
{
    /// <summary>
    /// The legal plays that aren't among <see cref="Plans"/>, by kind: every other attack and block (null in <paramref name="tooMany"/>'s way: more than
    /// <paramref name="most"/> are left out, and named there), actions held back, modes and targets not tried.
    /// </summary>
    public List<(string Kind, Plan Plan)> Unweighed(Game game, ChooseAction choose, List<Plan> plans, int most, List<string> tooMany)
    {
        var (state, me, options) = (game.State, choose.Player, choose.Options);
        List<(string, Plan)> others = [];
        var pass = options.FindIndex(x => x is PassPriority);
        if (pass >= 0 && state.StackIsEmpty && state.ActivePlayer == me && state.Step == Step.BeginCombat)
        {
            if (CombatPlans.EveryAttack(state, me, most) is not { } attacks)
                tooMany.Add("attack");
            else if (attacks.Count > 1)
            {
                var weighed = plans.Where(x => x.Attackers is not null).Select(x => CombatPlans.Shape(state, x.Attackers)).ToHashSet();
                others.AddRange(attacks.Where(x => !weighed.Contains(CombatPlans.Shape(state, x))).Select(x => ("attack", new Plan(pass, Attackers: x))));
            }
        }
        if (pass >= 0 && state.StackIsEmpty && state.ActivePlayer != me && state.Step == Step.DeclareAttackers)
        {
            if (CombatPlans.EveryBlock(state, me, most) is not { } blocks)
                tooMany.Add("block");
            else
            {
                var weighed = plans.Where(x => x.Blocks is not null).Select(x => CombatPlans.Shape(state, x.Blocks)).ToHashSet();
                others.AddRange(blocks.Where(x => !weighed.Contains(CombatPlans.Shape(state, x))).Select(x => ("block", new Plan(pass, Blocks: x))));
            }
        }
        var seen = plans.Select(x => Key(state, options[x.Action])).ToHashSet();
        var acted = seen.ToHashSet();
        for (var i = 0; i < options.Count; i++)
        {
            if (options[i] is ActivateAbility ability && PaidAutomatically(state, ability))
                continue;
            var key = Key(state, options[i]);
            if (options[i] is PassPriority && plans.Any(x => options[x.Action] is PlayLand))
                continue;
            var held = seen.Add(key);
            if (!held && !acted.Remove(key))
                continue;
            if (options[i] is not (CastSpell or ActivateAbility) || Run(game, choose, i, null) is not { } probe)
            {
                if (held)
                    others.Add((options[i] switch { PassPriority => "pass", PlayLand => "land", _ => "held back" }, new Plan(i)));
                continue;
            }
            var weighed = plans.Where(x => Key(state, options[x.Action]) == key).ToList();
            var modes = probe.Modes is { Options.Count: > 1 } asked ? asked.Options.Select((text, mode) => (Mode: (int?)mode, Text: text)).ToList() : [(null, null)];
            foreach (var (mode, text) in modes)
            {
                var tried = weighed.Where(x => x.Mode == mode).ToList();
                var alone = new Plan(i, Mode: mode, ModeText: text);
                var asks = (mode is null ? probe : Run(game, choose, i, mode))?.Found is { Candidates.Count: > 1 };
                if (tried.Count == 0 && (held || mode is not null) && !asks)
                    others.Add((held ? "held back" : "mode", alone));
                if ((mode is null ? probe : Run(game, choose, i, mode))?.Found is not { Candidates.Count: > 1 } prompt)
                    continue;
                var ranked = HeuristicAgent.Rank(state, prompt, _options.CardWards).Select(x => x.Target).ToList();
                var shapes = tried.Where(x => x.Targets is { Count: > 0 }).Select(x => Like(state, x.Targets[0])).ToHashSet();
                foreach (var target in prompt.Candidates)
                    if (shapes.Add(Like(state, target)))
                        others.Add((held ? "held back" : tried.Count == 0 && mode is not null ? "mode" : "target", alone with { Targets = [target, .. ranked.Where(x => !x.Equals(target)).Take(Math.Max(0, prompt.Min - 1))] }));
            }
        }
        return others;
    }

    /// <summary>The other answers to what the rollouts' player decides on the way of <paramref name="plan"/>: X, yes or no, one of several, what is sacrificed, discarded or chosen besides the first target. Not cards nobody has seen.</summary>
    public List<(string Kind, Plan Plan)> OtherAnswers(Game game, ChooseAction choose, Plan plan)
    {
        var heard = new Hearing(plan, game.State.Turn, _policy(1));
        try
        {
            game.Copy(game.State.Players.Select(p => p.Id == choose.Player ? heard : (IDecisionMaker)new Passing()).ToList(), seed: 0).Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn);
        }
        catch (Exception)
        {
            // (Stopped on purpose at the next choice of an action with nothing on the stack, or the copy failed: what was heard so far stands.)
        }
        List<(string, Plan)> others = [];
        foreach (var (at, decision, given, state) in heard.Asked)
        {
            void Add(string kind, DecisionResponse response) => others.Add((kind, plan with { Answer = new(at, decision.Prompt, response) }));
            switch (decision)
            {
                case YesNo:
                    Add("yes or no", given with { Yes = !given.Yes });
                    break;
                case ChooseOne one:
                    foreach (var i in Enumerable.Range(0, one.Options.Count).Where(i => i != given.Index).Take(8))
                        Add("one of several", DecisionResponse.Choose(i));
                    break;
                case ChooseNumber number:
                    foreach (var n in Enumerable.Range(number.Min, Math.Min(12, number.Max - number.Min + 1)).Where(n => n != given.Number))
                        Add("number", given with { Number = n });
                    break;
                case ChooseTargets { Candidates.Count: > 0 } targets when targets.Candidates.All(x => x.Object is not { } id || state.Object(id) is not { Zone: Zone.Library }):
                    var kind = targets.Prompt == "Choose a target" ? "further target" : targets.Prompt.Split(' ')[0].TrimEnd(':').ToLowerInvariant();
                    var picked = given.Targets ?? [];
                    var shapes = picked.Take(1).Select(x => Like(state, x)).ToHashSet();
                    if (targets.Min == 0 && picked.Count > 0)
                        Add(kind, DecisionResponse.Of(Enumerable.Empty<TargetRef>()));
                    foreach (var candidate in targets.Candidates)
                        if (shapes.Add(Like(state, candidate)))
                            Add(kind, DecisionResponse.Of([candidate, .. picked.Where(x => !x.Equals(candidate)).Take(Math.Max(0, Math.Max(targets.Min, picked.Count) - 1))]));
                    break;
            }
        }
        return others;
    }

    /// <summary>Each plan's worth where a rollout ends, on the deals <paramref name="from"/> onward, the same for every plan and none of them a search's own; null where a copy failed.</summary>
    public double?[][] Weigh(Game game, PlayerId me, List<Plan> plans, int from, int count, int decision)
    {
        var worth = plans.Select(_ => new double?[count]).ToArray();
        Parallel.For(0, plans.Count * count, new ParallelOptions { MaxDegreeOfParallelism = _options.Parallelism ?? Environment.ProcessorCount },
            job => worth[job / count][job % count] = Rollout(game, me, plans[job / count], Seed(-100_000 - decision, from + job % count), game.State.Turn + _options.Horizon));
        return worth;
    }

    /// <summary>Two targets that are the same but for their number.</summary>
    static string Like(GameState state, TargetRef target) =>
        target.Object is { } id && state.Object(id) is { } it ? CombatPlans.Looks(state, it) : target.ToString();

    sealed class Passing : IDecisionMaker
    {
        readonly HeuristicAgent _otherwise = new(0);
        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseAction choose ? DecisionResponse.Choose(Math.Max(0, choose.Options.FindIndex(x => x is PassPriority))) : _otherwise.Decide(state, decision);
    }

    /// <summary>Carries out a plan and notes what else its player is asked until the stack is empty again.</summary>
    sealed class Hearing(Plan plan, int turn, IDecisionMaker then) : IDecisionMaker
    {
        readonly Forced _forced = new(plan, turn, then);
        bool _acted;
        public List<(int At, Decision Decision, DecisionResponse Given, GameState State)> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction { Paying: null } choose && _acted)
                return state.StackIsEmpty ? throw new ProbeDone() : DecisionResponse.Choose(Math.Max(0, choose.Options.FindIndex(x => x is PassPriority)));
            _acted = true;
            var response = _forced.Decide(state, decision);
            if (_forced.Asked is { } at)
                Asked.Add((at, decision, response, state));
            return response;
        }
    }
}
