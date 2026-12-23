namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grifter's Blade, held whole with what it means.</summary>
/// <exampledoc>Grifter's Blade</exampledoc>
[WholeLine]
public class GriftersBladeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this equipment enters, choose a creature you control it could be attached to. if you do, it enters attached to that creature"];

    // As it enters, optionally attach to a creature you control.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["Enters"]),
            new Ir.Attach(
                ThisCard,
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), UpTo: true))));
}
