namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Premature Burial, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Premature Burial</exampledoc>
[Fallback]
public class PrematureBurialRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target nonblack creature that entered since your last turn ended"];

    // Destroys target nonblack creature that entered since your last turn ended.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [CardType.Creature],
                    [Not(ManaColor.Black)],
                    With: [
                        new Ir.Satisfying(
                            new Ir.Happened(
                                new Ir.ObjectEvent(new Ir.Reference(null, "who"), ["Entered"]),
                                "SinceYourLastTurnEnded"))]),
                Binding: "#1")));
}
