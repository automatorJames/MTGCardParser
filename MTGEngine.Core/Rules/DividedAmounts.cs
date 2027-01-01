
namespace MTGEngine.Core;

/// <summary>"Divided as you choose", "distribute among": the player says how much each gets, at least one for a target, as the spell or ability is put on the stack (601.2d).</summary>
public sealed partial class Game
{
    /// <summary>As evenly as it goes, the first ones getting the remainder.</summary>
    public static IReadOnlyList<int> Evenly(int total, int among) =>
        [.. Enumerable.Range(0, among).Select(n => total / among + (n < total % among ? 1 : 0))];

    /// <summary>How <paramref name="player"/> divides <paramref name="total"/>, <paramref name="least"/> to each at the least; an even division is suggested.</summary>
    public IReadOnlyList<int> Divide(PlayerId player, int total, IReadOnlyList<TargetRef> among, ObjectId? source, int least = 1)
    {
        if (among.Count < 2 || total <= among.Count * least)
            return Evenly(total, among.Count);
        List<int> shares = [];
        var left = total;
        for (var n = 0; n < among.Count - 1; n++)
        {
            var most = left - (among.Count - n - 1) * least;
            var even = (left + among.Count - n - 1) / (among.Count - n);
            var name = among[n].IsPlayer ? State.Player(among[n].Player.Value).Name : State.Object(among[n].Object.Value)?.Card.Name;
            var share = most <= least ? least : Math.Clamp(Decide(new ChooseNumber(player, $"Divide {total}: how much of the {left} left to {name}?", least, most, source) { Suggested = Math.Clamp(even, least, most) }).Number, least, most);
            shares.Add(share);
            left -= share;
        }
        shares.Add(left);
        return shares;
    }

    /// <summary>"Deals x damage divided as you choose among any number of targets, where x is …": x is what it is as the damage is divided, and so as the spell is cast.</summary>
    static bool DividesItsX(LetVariable let) =>
        let is { Name: "X" or "x", Definition: not null, Effect: DealDamage { Divided: "AsYouChoose", Portions: [{ Amount: Variable, To: ObjectSelector { Quantifier: Quantifier.Target } }] } or DistributeCounters { Targeted: true, Range: not "AtRandom", Counters.Count: Variable } };

    /// <summary>What was counted for <paramref name="let"/> as the resolving spell was cast, where it divides its x; null for any other.</summary>
    public int? DividedX(LetVariable let) =>
        DividesItsX(let) ? State.Stack.FirstOrDefault(x => x.Id == _resolvingItem)?.Divides : null;

    /// <summary>
    /// The item with what it divides among its targets divided; as it was where nothing is, or where how much there is to
    /// divide isn't known until it resolves (<see cref="SharesOf"/> asks then).
    /// </summary>
    StackItem WithShares(StackItem item)
    {
        if (item.Effects.SelectMany(e => MTGRulesIR.Lowering.NodeWalker.Nodes(e, x => x is not (Ability or WhenDone or Delayed))).OfType<LetVariable>().FirstOrDefault(DividesItsX) is { } let
            && Quantities.Evaluate(let.Definition, EffectContext.For(this, item, item.Subject)) is { } counted)
            item = item with { Divides = Math.Max(0, counted) };
        // ("Distribute up to that many counters among any number of other target creatures": with one target too, how many is said now.)
        var upTo = item.Targets.Count == 1 && item.Effects.SelectMany(e => MTGRulesIR.Lowering.NodeWalker.Nodes(e, x => x is not (Ability or WhenDone or Delayed))).Any(DistributesUpTo);
        if (item.Targets.Count < 2 && !upTo)
            return item;
        var dividing = item.Effects.SelectMany(e => MTGRulesIR.Lowering.NodeWalker.Nodes(e, x => x is not (Ability or WhenDone or Delayed)))
            .Where(x => x is DealDamage { Divided: "AsYouChoose", Portions.Count: 1 } or DistributeCounters { Targeted: true, Range: not "AtRandom" }).ToList();
        if (dividing.Count != 1)
            return item;
        var ctx = EffectContext.For(this, item, item.Subject);
        var (among, amount) = dividing[0] switch
        {
            DealDamage { Portions: [{ To: { } to, Amount: { } dealt }] } => (to, dealt),
            DistributeCounters counters => (counters.Among, counters.Counters.Count),
            _ => (null, null),
        };
        if (item.Divides is { } defined)
            ctx = ctx with { X = defined };
        if (among is not (ObjectSelector { Quantifier: Quantifier.Target } or Union) && dividing[0] is not DistributeCounters || amount is Special or AmountThisWay || Quantities.Evaluate(amount, ctx) is not { } total)
            return item;
        var targets = item.Targets.Where(Resolver.Targets(among, ctx).Contains).Distinct().ToList();
        // (Two damage among two targets is one to each, and stays so when one of them is gone: 608.2b.)
        if (targets.Count < 2 && !upTo || targets.Count == 0)
            return item;
        if (DistributesUpTo(dividing[0]) && total > targets.Count)
            total = Math.Clamp(Decide(new ChooseNumber(item.Controller, $"How many counters to distribute (up to {total})?", targets.Count, total, item.Source) { Suggested = total }).Number, targets.Count, total);
        var shares = Divide(item.Controller, total, targets, item.Source);
        return item with { Shares = [.. item.Targets.Select((x, n) => item.Targets.IndexOf(x) == n && targets.IndexOf(x) is >= 0 and var at ? shares[at] : 0)] };
    }

    /// <summary>"Damage equal to its power divided as you choose" (Living Inferno): as much as the power was when it was divided, whatever it is by now.</summary>
    static bool DividesACharacteristic(StackItem item) =>
        item.Effects.SelectMany(e => MTGRulesIR.Lowering.NodeWalker.Nodes(e, x => x is not (Ability or WhenDone or Delayed))).Any(x => x is DealDamage { Divided: "AsYouChoose", Portions: [{ Amount: CharacteristicOf }] });

    static bool DistributesUpTo(IrNode node) => node is DistributeCounters { Targeted: true, Counters: { Prefix: "UpTo", Count: Fixed } };

    /// <summary>
    /// "If you gained life this turn, distribute up to that many +1/+1 counters among any number of other target creatures" (Lathiel): as many as it
    /// is as the ability goes on the stack, where its targets are chosen and the counters divided; life gained after that changes nothing.
    /// </summary>
    Effect WithLifeGainedCounted(Effect effect, PlayerId controller) =>
        effect is Conditional { If: Happened { Event: NamedEvent { Kind: "YouGainedLife" } }, Then: DistributeCounters { Targeted: true, Counters: { Count: Special { Kind: "ThatMany" } } spec } distribute } gained
            ? gained with { Then = distribute with { Counters = spec with { Count = new Fixed(State.Player(controller).LifeGainedThisTurn) } } }
            : effect;

    /// <summary>What each of <paramref name="among"/> gets of <paramref name="total"/>: as it was divided when the resolving item was put on the stack (what a target now illegal was to get is lost), or divided now.</summary>
    public IReadOnlyList<int> SharesOf(PlayerId player, int total, IReadOnlyList<TargetRef> among, ObjectId? source, int least = 1)
    {
        if (State.Stack.FirstOrDefault(x => x.Id == _resolvingItem) is { Shares: { } said } item && said.Count == item.Targets.Count && (said.Sum() == total || DividesACharacteristic(item) || said.Sum() < total && item.Effects.SelectMany(e => MTGRulesIR.Lowering.NodeWalker.Nodes(e)).Any(DistributesUpTo)) && among.All(item.Targets.Contains))
            return [.. among.Select(x => said[item.Targets.IndexOf(x)])];
        return Divide(player, total, among, source, least);
    }
}
