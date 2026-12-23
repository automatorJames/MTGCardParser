namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Once Upon a Time, held whole with what it means.</summary>
/// <exampledoc>Once Upon a Time</exampledoc>
[WholeLine]
public class OnceUponATimeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if this spell is the first spell you've cast this game, you may cast it without paying its mana cost"];

    // Free alternative cost if you haven't cast a spell this game.
    public Ir.IrNode Means => new Ir.AlternativeCost(
        new Ir.PayMana(["{0}"]),
        "ThisSpellsManaCost",
        If: new Ir.Happened(
            new Ir.PlayerAction(You, "DidntCast", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]))),
            "ThisGame"));
}
