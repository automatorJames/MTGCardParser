using MTGEngine.Agents.Search;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// When and on what the simple player puts its equipment (<c>equips</c>): before combat on the creature that makes the best attack, with mana
/// nothing else wanted, and after combat on some creature rather than none. Without it an equip ability was one of the odd things it does now
/// and then, one time in twelve, on its most valuable creature whether or not that could attack.
/// </summary>
static class Equipping
{
    /// <summary>The equip ability to activate now on its own main phase, or null: none that costs more than mana (Dissection Tools' creature), and none for an equipment whose creature can attack as it is.</summary>
    public static int? Best(GameState state, PlayerId me, IReadOnlyList<LegalAction> options, Func<ActivateAbility, bool> done)
    {
        List<ObjectId> able = null;
        for (var i = 0; i < options.Count; i++)
        {
            if (options[i] is not ActivateAbility action || done(action) || state.Object(action.Source) is not { } equipment
                || Characteristics.AbilitiesOf(state, equipment).ElementAtOrDefault(action.Index) is not ActivatedAbility { Effect: Attach { Attachment: Self } } ability || ability.Costs.Any(x => x is not PayMana))
                continue;
            able ??= Able(state, me);
            var bearer = equipment.AttachedTo is { } on && state.Object(on) is { Zone: MTGEngine.Core.Zone.Battlefield } held && held.Controller == me ? held : null;
            if (state.Step == Step.Main1 ? able.Count > 0 && (bearer is null || !able.Contains(bearer.Id)) : bearer is null)
                return i;
        }
        return null;
    }

    /// <summary>How good a bearer each of its creatures makes: one that can attack this turn before one that can't, one that would attack anyway before one kept home by the blockers, then the strongest.</summary>
    public static Func<TargetRef, double> Bearers(GameState state, PlayerId me)
    {
        var able = state.ActivePlayer == me && state.Step <= Step.Main1 ? Able(state, me) : [];
        var going = able.Count == 0 ? [] : CombatPlans.SensibleAttack(state, me, able);
        return x => x.Object is not { } id || state.Object(id) is not { } creature ? 0
            : Characteristics.Of(state, creature) is var traits && creature.Controller != me ? -1 - traits.Power
            : 1 + (able.Contains(id) ? 100 : 0) + (going.Contains(id) ? 50 : 0) + Math.Max(0, traits.Power) + 0.5 * Math.Max(0, traits.Toughness - creature.Damage);
    }

    /// <summary>Its creatures that can attack this turn.</summary>
    public static List<ObjectId> Able(GameState state, PlayerId me) =>
        [.. state.Battlefield.Where(x => x.Controller == me && !x.Tapped && Characteristics.Of(state, x) is { IsCreature: true } traits && !traits.HasKeyword("Defender")
            && (!x.EnteredThisTurn || traits.HasKeyword("Haste")) && CombatPlans.May(state, x, traits, "Attack")).Select(x => x.Id)];
}
