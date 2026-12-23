namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Teferi, Timeless Voyager, held whole with what it means.</summary>
/// <exampledoc>Teferi, Timeless Voyager</exampledoc>
[WholeLine]
public class TeferiTimelessVoyagerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−8]: each creature target opponent controls phases out. until the end of your next turn, they can't phase in. (treat them and anything attached to them as though they don't exist"];

    // Keeping them phased out through your next turn is not represented.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -8,
        Steps(
            new Ir.Phasing(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")))),
                "Out"),
            new Ir.CantPhase(new Ir.Reference(null, "they"), "In", new Ir.UntilPhase(new("Turn", "End", You, true)))));
}
