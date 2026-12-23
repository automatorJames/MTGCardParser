namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Apex Observatory, held whole with what it means.</summary>
/// <exampledoc>Apex Observatory</exampledoc>
[Fallback]
public class ApexObservatoryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as it enters, choose a card type shared among two exiled cards used to craft it"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(new Ir.ObjectEvent(ThisCard, ["Enters"]), new Ir.ChooseEffect(You, ["CardTypeSharedByCrafted"])));
}
