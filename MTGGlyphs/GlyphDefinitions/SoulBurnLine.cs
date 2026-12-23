namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Soul Burn, held whole with what it means.</summary>
/// <exampledoc>Soul Burn</exampledoc>
[WholeLine]
public class SoulBurnLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals x damage to any target. you gain life equal to the damage dealt, but not more than the amount of {b} spent on x, the player's life total before the damage was dealt, the planeswalker's loyalty before the damage was dealt, or the creature's toughness"];

    // X damage; life as dealt, no more than the {B} on X.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [new(new Ir.Variable("X"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#1"))]),
            new Ir.GainLife(
                You,
                new Ir.Arithmetic(
                    new Ir.AmountThisWay("DamageDealtUpToWhatItHad"),
                    "Min",
                    new Ir.Arithmetic(
                        new Ir.Variable("X"),
                        "Min",
                        new Ir.Arithmetic(new Ir.Arithmetic(new Ir.AmountOfManaSpent(ThisCard, "Black"), "Minus", 1), "Max", 0))))));
}
