namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mandate of Peace, held whole with what it means.</summary>
/// <exampledoc>Mandate of Peace</exampledoc>
[WholeLine]
public class MandateOfPeaceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["end the combat phase. (remove all attackers and blockers from combat. exile all spells and abilities from the stack, including this spell"];

    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.EndTheTurn(true));
}
