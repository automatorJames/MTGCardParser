namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Invert // Invent, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Invert // Invent</exampledoc>
[Fallback]
public class InvertRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["switch the power and toughness of each of up to two target creatures until end of turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.SwitchStats(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 2, true),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
