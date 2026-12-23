namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Abandoned Sarcophagus, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Abandoned Sarcophagus</exampledoc>
[Fallback]
public class AbandonedSarcophagusRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast spells that have a cycling ability from your graveyard"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MayPlayFrom(
            You,
            [
                new(
                    "Cast",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], With: [new Ir.HasKeywords(["Cycling"])])))],
            new("Graveyard", You)));
}
