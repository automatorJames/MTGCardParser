namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Savor the Moment, held whole with what it means.</summary>
/// <exampledoc>Savor the Moment</exampledoc>
[WholeLine]
public class SavorTheMomentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["take an extra turn after this one. skip the untap step of that turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(Steps(new Ir.ExtraTurn(You, true), new Ir.Skip(You, new("UntapStep", Whose: You, Next: true))));
}
