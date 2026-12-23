namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Blinding Beam, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Blinding Beam</exampledoc>
[Fallback]
public class BlindingBeamRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• creatures don't untap during target player's next untap step"];

    public Ir.IrNode Means => new Ir.Mode(
        new Ir.DoesntUntap(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])),
            new("UntapStep", Whose: new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"), Next: true)));
}
