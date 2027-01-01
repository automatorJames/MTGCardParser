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

    /// <summary>
    /// The legal plays this bot wouldn't weigh at a choice, each with why (a filter by its name, a cap, a combination no rule makes), and those it would. It decides the choice for that,
    /// so it's asked of a bot that plays no game. Mana abilities on their own aren't plays, nor is passing with a land to play. An attack or block: whose creature is in no listed one, or how it is put together.
    /// </summary>
    public (List<Plan> Weighed, List<(string Why, Plan Plan)> Out) LeftOut(Game game, ChooseAction choose, int most, List<string> tooMany)
    {
        var (state, me, options) = (game.State, choose.Player, choose.Options);
        var listed = Plans(game, choose);
        (_weighed, LastPlan) = ([], null);
        var taken = Decide(game, choose);
        var weighed = _weighed.Count > 0 ? _weighed.Select(x => x.Plan).ToList() : [LastPlan ?? new Plan(taken.Index)];
        List<(string, Plan)> left = [];
        var pass = options.FindIndex(x => x is PassPriority);
        var last = state.ActivePlayer == me && state.Step == Step.Main2 && state.StackIsEmpty;
        // What was listed and then struck out as the choice was made.
        foreach (var p in listed.Where(p => !weighed.Any(w => w.Action == p.Action && w.Mode == p.Mode && w.Attackers == p.Attackers && w.Blocks == p.Blocks && (w.Targets ?? []).SequenceEqual(p.Targets ?? []))))
            left.Add((_weighed.Count == 0 ? "struck: another taken unweighed"
                : options[p.Action] is PassPriority ? "struck: passing, with something to cast"
                : ChangesNoCombat(game, me, options, p, pass) ? "struck: a trick that changes nothing" : TapsAnAttackerForALand(game, me, options, p) ? "struck: taps an attacker with a land to play" : MovesItOnceMore(state, me, options, p) ? "struck: equipment moved again"
                : Heuristics.Restraint.SacrificesLands(state, options[p.Action]) ? "struck: gives up lands"
                : Heuristics.Restraint.ArrivesIdle(state, me, options[p.Action], _options.Returns) ? "struck: arrives idle"
                : state.Step == Step.Main1 && NothingForCombat(game, me, options, p) ? "struck: nothing for this combat (Later)"
                : state.ActivePlayer != me && state.Step < Step.DeclareAttackers && (state.StackIsEmpty ? state : After(game, me, new Plan(pass))) is { } without && AsGoodAfterAttackers(game, me, options, p, without) ? "struck: as good once attackers are declared (Lurks)"
                : state.ActivePlayer == me && state.Step == Step.DeclareAttackers && AsGoodAfterBlocks(game, me, options, p) ? "struck: as good after the blocks (Blocked)"
                : ChangesNothingYet(game, me, options, p) ? "struck: as good later (Unhurried)" : "struck: other", p));
        foreach (var (kind, plan) in Unweighed(game, choose, listed, most, tooMany))
            left.Add((kind switch
            {
                "attack" => WhyNoAttack(state, me, listed, plan),
                "block" => plan.Blocks.Count == 0 ? "block: none at all" : plan.Blocks.Any(b => !listed.Any(x => x.Blocks?.Contains(b) == true)) ? "block: this blocker on this attacker" : "block: these together",
                "mode" or "target" => kind,
                _ => WhyNot(state, me, options, plan.Action),
            }, plan));
        return (weighed, left);
    }

    string WhyNoAttack(GameState state, PlayerId me, List<Plan> listed, Plan plan)
    {
        if (plan.Attackers.Count == 0)
            return "attack: none at all";
        if (CombatPlans.DeadOnTheSwingBack(state, me, plan.Attackers, held: true))
            return "attack: dead on the swing back";
        var never = plan.Attackers.Where(a => !listed.Any(x => x.Attackers?.Contains(a) == true)).Select(state.Object).ToList();
        return never.Any(x => CombatPlans.StaysForItsTap(state, x)) ? "attack: a creature that taps for something"
            : never.Count > 0 ? "attack: a creature kept home" : "attack: these together";
    }

    /// <summary>Why an action is none of <see cref="Candidates"/>: the first of its rules that says so, asked again in their order.</summary>
    string WhyNot(GameState state, PlayerId me, ImmutableList<LegalAction> options, int i)
    {
        var action = options[i];
        var mine = state.Priority == state.ActivePlayer;
        var bare = new SearchAgent(fallback, _options with { MaxCandidates = 1000 }) { _preferred = _preferred, _moved = _moved };
        if (bare.Candidates(state, options).Contains(i))
            return Candidates(state, options).Contains(i) ? "held: no target worth it" : "cap: too many actions";
        SearchAgent With(SearchOptions o) => new(fallback, o with { MaxCandidates = 1000 }) { _preferred = _preferred, _moved = _moved };
        foreach (var (name, freed) in new (string, SearchOptions)[] { ("pass, a land to play", _options with { LandDrop = false }), ("trick kept (HoldTricks)", _options with { HoldTricks = false }), ("instant kept in its own main phase (HoldInstants)", _options with { HoldInstants = false }),
            ("trick for little damage (SaveTricks)", _options with { SaveTricks = false }), ("kept (Careful)", _options with { Careful = false }), ("kept (Timely)", _options with { Timely = false }), ("equipment moves once (EquipOnce)", _options with { EquipOnce = false }), ("another land better (WiseLands)", _options with { WiseLands = false }),
            ("instant kept, a trick", _options with { HoldInstants = false, HoldTricks = false, SaveTricks = false }), ("instant kept, careful", _options with { HoldInstants = false, Careful = false }) })
            if (With(freed).Candidates(state, options).Contains(i))
                return "held: " + name;
        if (action is PlayLand)
            return Heuristics.Restraint.HoldLastLand(state, state.ActivePlayer) ? "held: the last land (HoldLastLand)" : "held: land";
        if (action is PassPriority)
            return "held: passing";
        var rules = new (string Name, bool Says)[]
        {
            ("Pointless", action is ActivateAbility ability && Heuristics.Restraint.Pointless(state, me, ability)), ("DecksItself", Heuristics.Restraint.DecksItself(state, me, action)), ("DuplicateLegend", Heuristics.Restraint.DuplicateLegend(state, me, action)),
            ("FogForNothing", Heuristics.Restraint.FogForNothing(state, me, action)), ("FightersOnly", Heuristics.FightersOnly.ForNothing(state, me, action)), ("NoAnswer", Heuristics.Thefts.NoAnswer(state, me, action)), ("HelpsOnlyThem", Heuristics.Restraint.HelpsOnlyThem(state, me, action)), ("CountersNothing", Heuristics.Restraint.CountersNothing(state, me, action)), ("CounteredOnCast", Heuristics.Restraint.CounteredOnCast(state, me, action)),
            ("RitualForNothing", Heuristics.Restraint.RitualForNothing(state, me, action)), ("SacrificesForLife", Heuristics.Restraint.SacrificesForLife(state, me, action)), ("FindsNothing", Heuristics.Restraint.FindsNothing(state, me, action)), ("ExpiresUnused", Heuristics.Restraint.ExpiresUnused(state, me, action)),
            ("ReturnsOnlyItself", Heuristics.Restraint.ReturnsOnlyItself(state, me, action)), ("SpellWasted", Heuristics.Restraint.SpellWasted(state, me, action)), ("SpendsLifeSaver", Heuristics.Restraint.SpendsLifeSaver(state, me, action)), ("SpendsCombatAnswer", Heuristics.Restraint.SpendsCombatAnswer(state, me, action)),
            ("land first, it discards", DiscardsOwnCards(state, action)), ("a land finder first", LandFinders(state, me, options) is { Count: > 0 } finders && !finders.Contains(i)),
            ("shield, no threat", action is CastSpell { } shield && state.Object(shield.Card) is { } shielding && Heuristics.Restraint.Shields(shielding.Card) && !Heuristics.Restraint.UnderThreat(state, me)),
            ("answer, nothing to answer", state.StackIsEmpty && mine && action is CastSpell { } answer && state.Object(answer.Card) is { } answering && CardRoles.AnswersTheStack(answering.Card)),
            ("own permanent on the stack", state.Stack.Count > 0 && state.Stack[^1].Controller == me && action is CastSpell),
        };
        return "held: " + (rules.Where(x => x.Says).Select(x => x.Name).FirstOrDefault() ?? "another rule");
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
