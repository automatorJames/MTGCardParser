using System.Collections.Immutable;
using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// Offering: "goblin offering (you may cast this spell any time you could cast an instant by sacrificing a goblin and paying
/// the difference in mana costs between this and the sacrificed goblin. Mana cost includes color.)" The spell is cast at
/// instant speed, a creature of the named type is sacrificed as it's cast, and its mana cost comes off the spell's: colour for
/// colour, with colored mana the spell's cost has none of coming off its generic mana.
/// </summary>
public sealed partial class Game
{
    /// <summary>The alternative index that marks casting by offering.</summary>
    const int OfferingCast = -37;

    /// <summary>The creature type an offering names ("goblin offering"), if the card has offering.</summary>
    static string OfferingType(CardDefinition card) =>
        card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).FirstOrDefault(x => x.Keyword == "Offering")?.Parameter;

    /// <summary>What <paramref name="cost"/> comes to once reduced by <paramref name="by"/>, a mana cost (mana cost includes color).</summary>
    static ManaCost ReducedByManaCost(ManaCost cost, ManaCost by)
    {
        var generic = by.Generic + by.Colorless + by.Hybrid.Count + by.Snow;
        var colored = cost.Colored.ToBuilder();
        foreach (var (color, amount) in by.Colored)
        {
            var taken = Math.Min(amount, colored.GetValueOrDefault(color));
            if (taken > 0)
                colored[color] -= taken;
            generic += amount - taken;
        }
        return (cost with { Colored = colored.Where(x => x.Value > 0).ToImmutableDictionary() }).AdjustGeneric(-generic);
    }

    /// <summary>The creatures <paramref name="player"/> could sacrifice to cast <paramref name="obj"/> by offering and still pay the rest.</summary>
    ImmutableList<GameObject> OfferingFodder(GameObject obj, PlayerId player)
    {
        if (OfferingType(obj.Card) is not { } type)
            return [];
        return State.Battlefield.Where(x => x.Controller == player && x.Id != obj.Id && Characteristics.Of(State, x) is var seen
                // "Artifact offering" (Blast-Furnace Hellkite) names a card type.
                && (string.Equals(type, "artifact", StringComparison.OrdinalIgnoreCase) ? seen.Types.Contains("Artifact")
                    : seen.IsCreature && seen.Subtypes.Any(s => string.Equals(s, type, StringComparison.OrdinalIgnoreCase)))
                && ManaPayment.CanPay(State, player, CostToCast(obj, player, ReducedByManaCost(obj.Card.ManaCost, x.Card.ManaCost).Plus(RequiredAdditionalMana(obj, player)), null),
                    HasConvoke(obj, obj.Card, player), new ManaPayment.Purpose(Spell: obj)))
            .ToImmutableList();
    }

    /// <summary>Casting <paramref name="obj"/> from the hand by offering, any time its owner could cast an instant.</summary>
    IEnumerable<LegalAction> OfferingActions(GameObject obj, PlayerId player)
    {
        if (OfferingType(obj.Card) is null || !TargetsAvailable(SpellSlots(obj.Card), player, obj.Id) || !ModesAvailable(obj.Card, player, obj.Id) || OfferingFodder(obj, player).Count == 0)
            yield break;
        yield return new CastSpell(obj.Id, 0, Alternative: OfferingCast);
    }

    /// <summary>Offering, as the spell is cast: a creature of the named type is sacrificed, and its mana cost comes off what's paid.</summary>
    bool PlanOffering(GameObject obj, PlayerId player, ref ManaCost mana)
    {
        var fodder = OfferingFodder(obj, player);
        if (fodder.Count == 0)
            return false;
        var candidates = fodder.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        var picked = Decide(new ChooseTargets(player, $"Offering: sacrifice {(OfferingType(obj.Card) is "artifact" or "Artifact" ? "an artifact" : "a creature")} to cast {obj.Card.Name}", candidates, 1, 1)).FirstOffered(candidates, candidates[0]);
        var offered = State.Object(picked.Object.Value);
        if (offered is null || !Sacrifice(player, offered.Id))
            return false;
        mana = ReducedByManaCost(mana, offered.Card.ManaCost);
        return true;
    }
}
