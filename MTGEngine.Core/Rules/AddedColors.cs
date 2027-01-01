using System.Collections.Immutable;

namespace MTGEngine.Core;

/// <summary>
/// "Whenever enchanted land is tapped for mana, its controller adds an additional one mana of any color" (Fertile Ground), "… two mana in any
/// combination of colors" (Dawn's Reflection): the color is chosen as the triggered mana ability resolves, and a payment that taps the land by
/// itself chooses what the cost asks for.
/// </summary>
static partial class ManaPayment
{
    /// <summary>The source once for each choice of the added colors that <paramref name="cost"/> asks for; green where it asks for none, any color paying generic mana.</summary>
    static IEnumerable<Source> WithAddedColors(Source source, ManaCost cost)
    {
        if (source.Any == 0)
            return [source];
        List<Color> asked = [.. Colors.All.Where(x => cost.Colored.GetValueOrDefault(x) > 0 || cost.Hybrid.Any(h => h.Contains(x)))];
        if (asked.Count == 0)
            asked.Add(Color.Green);
        IEnumerable<ImmutableList<Color>> Of(int count, int from) =>
            count == 0 ? [[]] : Enumerable.Range(from, asked.Count - from).SelectMany(i => Of(count - 1, i).Select(rest => rest.Insert(0, asked[i])));
        // (More than four, and the rest are of the first color asked for.)
        return Of(Math.Min(source.Any, 4), 0).Select(x => x.AddRange(Enumerable.Repeat(asked[0], source.Any - x.Count)))
            .Select(x => source with { Extra = [.. source.Extra.IsDefault ? [] : source.Extra, .. x.Select(c => (Color?)c)], Any = 0, Chosen = [.. x] });
    }

    static EffectContext AsItTriggers(GameState state, PlayerId player, ObjectId source, TriggeredAbility ability, ObjectId tapped) =>
        EffectContext.Snapshot(state, player, source) with
        {
            Last = [TargetRef.Of(tapped)], TriggerSubject = TargetRef.Of(tapped),
            Bindings = ability.Trigger is ObjectEvent { Subject: ObjectSelector { Binding: { } binding } } ? new Dictionary<string, ImmutableList<TargetRef>> { [binding] = [TargetRef.Of(tapped)] } : null,
        };
}

public sealed partial class Game
{
    /// <summary>The colors a payment under way has the triggered mana abilities of what it taps add, in the order they ask.</summary>
    readonly Queue<Color> _addedColors = [];

    /// <summary>The color of mana <paramref name="player"/> chooses among <paramref name="open"/>: what a payment under way taps a permanent for, else as they say.</summary>
    internal Color ChooseManaColor(PlayerId player, IReadOnlyList<Color> open) =>
        _addedColors.TryDequeue(out var due) && open.Contains(due) ? due
            : open[Math.Clamp(Decide(new ChooseOne(player, "Choose a color", open.Select(x => x.ToString()).ToImmutableList())).Index, 0, open.Count - 1)];

    /// <summary>
    /// Sets aside the colors <paramref name="plan"/>'s source at <paramref name="at"/> is tapped for besides its own mana. One the payment
    /// makes do without is left for the player to choose: that mana stays in their pool.
    /// </summary>
    void ExpectColors(PlayerId player, ImmutableList<(ManaPayment.Source Source, Color? Color)> plan, int at, ManaCost cost, ManaPayment.Purpose purpose)
    {
        _addedColors.Clear();
        if (plan[at].Source is not { Chosen: { IsDefaultOrEmpty: false } chosen } source)
            return;
        var needed = chosen.ToList();
        if (!plan.Any(x => x.Source.Filter))
        {
            var others = (source with { Extra = [.. source.Extra.SkipLast(chosen.Length)] }).Made(plan[at].Color).Concat(plan.Skip(at + 1).SelectMany(x => x.Source.Made(x.Color)))
                .Aggregate(ManaPayment.Usable(State, player, purpose), (pool, x) => x is { } color ? pool.Add(color) : pool.AddColorless());
            foreach (var color in chosen)
                if (needed.Where((_, i) => i != needed.IndexOf(color)).Aggregate(others, (pool, x) => pool.Add(x)).Pay(cost) is not null)
                    needed.Remove(color);
        }
        foreach (var color in needed)
            _addedColors.Enqueue(color);
    }
}
