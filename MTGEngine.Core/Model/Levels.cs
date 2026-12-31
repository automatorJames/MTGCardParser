namespace MTGEngine.Core;

/// <summary>
/// Level up and class levels. A leveler's "level 1-3" and "level 4+" lines head the stats and abilities it has while
/// its level counters are in that range; a class's "{r}{g}: level 2" heads the abilities it has from that level on.
/// Each such ability becomes one that holds only then: stats and keywords as statics with that condition, statics
/// and triggers with it added, activated abilities limited to it.
/// </summary>
public static class Levels
{
    /// <summary>A replacement ability under a level or class level, with the condition it holds under.</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplacementAbility, Condition> Gated = new();

    /// <summary>The level condition a replacement ability holds under, or null for one not under a level.</summary>
    public static Condition GateOf(ReplacementAbility ability) => Gated.TryGetValue(ability, out var holds) ? holds : null;

    /// <summary>Whether <paramref name="ability"/> is one <paramref name="holder"/> has at its level (any ability not under a level is).</summary>
    public static bool HasAtLevel(Ability ability, GameState state, GameObject holder) =>
        ability is not ReplacementAbility replacement || !Gated.TryGetValue(replacement, out var holds)
        || Conditions.Evaluate(holds, EffectContext.Snapshot(state, holder.Controller, holder.Id)) == true;

    static Condition Counters(string kind, int count, Comparison comparison) =>
        new HasCountersCondition(new Self(), new CounterSpec(kind, new Bound(new Fixed(count), comparison)));

    static Condition Range(LevelRange range, string counter) =>
        range.OrMore || range.High <= 0
            ? Counters(counter, range.Low, Comparison.GreaterOrEqual)
            : new And([Counters(counter, range.Low, Comparison.GreaterOrEqual), Counters(counter, range.High, Comparison.LessOrEqual)]);

    /// <summary>A class is level 1 to begin with; each level gained after that is a "class-level" counter.</summary>
    static Condition ClassLevel(int level) => Counters("class-level", level - 1, Comparison.GreaterOrEqual);

    static Condition Both(Condition first, Condition second) => first is null ? second : new And([first, second]);

    /// <summary>A spacecraft's "N+ | ability" row holds while it has N or more charge counters; with power and toughness, it's an artifact creature at its highest row.</summary>
    static IEnumerable<Ability> Stationed(List<Ability> list, bool stationCreature)
    {
        var rows = list.OfType<StationThresholdRow>().ToList();
        if (rows.Count == 0)
            return list;
        // A box holds all that is written in it, not its first line only (721.2a): "8+ | Flying", and below that "whenever you sacrifice a
        // land, each opponent loses 2 life" (Hearthhull) up to the next box.
        List<Ability> rewritten = [.. list.TakeWhile(x => x is not StationThresholdRow)], box = [];
        foreach (var ability in list.Skip(rewritten.Count).Append(null))
        {
            if (ability is null or StationThresholdRow)
            {
                rewritten.AddRange(Rewrite(box, "charge"));
                box.Clear();
            }
            if (ability is StationThresholdRow row)
                // ("3+ | You may play an additional land on each of your turns": a static written as an effect.)
                box.AddRange([new LevelRange(row.Threshold, 0, true), CardDefinition.AsStatic(row.Ability)]);
            else if (ability is not null)
                box.Add(ability);
        }
        if (stationCreature)
            rewritten.Add(new StaticAbility(new Animate(new Self(), Types: ["Creature"], InAddition: true), Counters("charge", rows.Max(x => x.Threshold), Comparison.GreaterOrEqual)));
        return rewritten;
    }

    public static IEnumerable<Ability> Rewrite(IEnumerable<Ability> abilities, bool stationCreature) => Rewrite(Stationed(abilities.ToList(), stationCreature).ToList(), "level");

    static IEnumerable<Ability> Rewrite(IEnumerable<Ability> abilities, string counter)
    {
        Condition holds = null;
        var list = abilities.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var ability = list[i];
            switch (ability)
            {
                case LevelRange range:
                    holds = Range(range, counter);
                    continue;
                case ActivatedAbility { Effect: GainClassLevel gain } activated:
                    holds = ClassLevel(gain.Level);
                    // Gaining a level is a sorcery-speed ability, and only for the next level.
                    yield return activated;
                    yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed)), new Timing("If", If: Counters("class-level", gain.Level - 2, Comparison.Equal))]);
                    continue;
            }
            if (holds is null)
            {
                yield return ability;
                continue;
            }
            switch (ability)
            {
                case StatsLine stats:
                    yield return new StaticAbility(new Pump(new Self(), BaseStats: new StatsMod(stats.Power, stats.Toughness)), holds);
                    break;
                case KeywordLine line:
                    yield return new StaticAbility(new GrantAbility(new Self(), line), holds);
                    break;
                case StaticAbility statics:
                    yield return statics with { While = Both(statics.While, holds) };
                    break;
                case TriggeredAbility triggered:
                    yield return triggered with { If = Both(triggered.If, holds) };
                    break;
                // "Level 3: if you would put one or more counters on a permanent or player, put twice that many …": a
                // replacement the permanent has from that level on (Characteristics leaves it out until then).
                case ReplacementAbility replacement:
                {
                    var gated = new ReplacementAbility(replacement.Effect);
                    Gated.AddOrUpdate(gated, holds);
                    yield return gated;
                    break;
                }
                case ActivatedAbility activated:
                    yield return activated;
                    if (i + 1 < list.Count && list[i + 1] is ActivationLimits limits)
                    {
                        yield return limits with { Timings = [.. limits.Timings, new Timing("If", If: holds)] };
                        i++;
                    }
                    else
                        yield return new ActivationLimits([new Timing("If", If: holds)]);
                    break;
                default:
                    yield return ability;
                    break;
            }
        }
    }
}
