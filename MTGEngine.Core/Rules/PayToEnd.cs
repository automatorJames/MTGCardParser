using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>End an effect that says "you may pay {w} to end this effect": a special action, any time its controller has priority.</summary>
public sealed record EndEffect(ObjectId Permanent) : LegalAction { public override string ToString() => $"pay to end the effect on {Permanent}"; }

/// <summary>
/// "{w}, {t}: this creature loses this ability and becomes an aura enchantment with enchant creature. Attach it to target
/// creature. You may pay {w} to end this effect." The ability's lasting effects on the permanent hold until its controller
/// pays to end them. The <see cref="PayToEnd"/> step that closes the ability records the cost on the permanent
/// (<see cref="PayToEndChoice"/>). While it's recorded, the permanent has lost the ability that made it. Paying ends the
/// lasting effects on it that have no end of their own, and unattaches it. It is a creature again, with the ability back.
/// </summary>
public sealed partial class Game
{
    public const string PayToEndChoice = "PayToEnd";

    /// <summary>The cost recorded to end the effect on <paramref name="permanent"/>, if one is running.</summary>
    static ManaCost EndCostOf(GameObject permanent) =>
        permanent.Chosen(PayToEndChoice) is { Length: > 0 } symbols ? ManaCost.Parse(symbols) : null;

    /// <summary>Whether an activated ability is one whose effect can be paid to end: "this creature loses this ability" while that effect runs.</summary>
    public static bool EndsByPaying(Effect effect) =>
        effect is PayToEnd || effect is Sequence { Steps: var steps } && steps.Any(EndsByPaying);

    /// <summary>Whether <paramref name="permanent"/> has lost an ability whose effect, now running on it, can be paid to end.</summary>
    static bool LostWhileRunning(GameObject permanent, Ability ability) =>
        ability is ActivatedAbility { Effect: var effect } && EndsByPaying(effect) && EndCostOf(permanent) is not null;

    /// <summary>The effects <paramref name="player"/> could pay to end now.</summary>
    IEnumerable<LegalAction> EndEffectActions(PlayerId player)
    {
        foreach (var permanent in State.Battlefield.Where(x => x.Controller == player).ToList())
            if (EndCostOf(permanent) is { } cost && ManaPayment.CanPay(State, player, cost, purpose: new ManaPayment.Purpose(Activating: permanent)))
                yield return new EndEffect(permanent.Id);
    }

    /// <summary>Pays to end the effect on <paramref name="id"/>: its lasting effects end and it's unattached.</summary>
    void EndEffectByPaying(ObjectId id, PlayerId player)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield } permanent || permanent.Controller != player || EndCostOf(permanent) is not { } cost)
            return;
        if (!Pay(player, cost, purpose: new ManaPayment.Purpose(Activating: permanent)))
            return;
        foreach (var lasting in State.Temporary.Where(x => x.Target == id && x.UntilEndOfTurn is null && x.Until is null && x.While is null).ToList())
            Emit(new TemporaryEffectEnded(lasting));
        Emit(new ChoiceRecorded(id, PayToEndChoice, ""));
        if (State.Object(id)?.AttachedTo is not null)
            Emit(new Attached(id, null));
    }
}
