namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Season of the Bold, held whole with what it means.</summary>
/// <exampledoc>Season of the Bold</exampledoc>
[WholeLine]
public class SeasonOfTheBoldLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{p}{p}{p} — until the end of your next turn, whenever you cast a spell, ", Nib.This, " deals 2 damage to up to one target creature"];

    // A trigger that lasts until the end of your next turn (Mountain Titan's shape), not one delayed until then.
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.Lasting(
            new Ir.Delayed(
                new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]))),
                new Ir.DealDamage(
                    ThisCard,
                    [new(2, new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), UpTo: true, Binding: "#2"))])),
            new Ir.UntilPhase(new("Turn", "End", You, true))),
        new Ir.PawprintCost(3));
}
