namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Abandoned Sarcophagus, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Abandoned Sarcophagus</exampledoc>
[Fallback]
public class AbandonedSarcophagusRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a card that has a cycling ability would be put into your graveyard from anywhere and it wasn't cycled, exile it instead"];

    // "and it wasn't cycled" is not expressed - a cycled card goes to the graveyard first, which the engine's cycling does directly.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], With: [new Ir.HasKeywords(["Cycling"])]),
                    Binding: "#1"),
                ["IsPutIntoAGraveyardFromAnywhere"],
                ZoneOwner: You),
            new Ir.Exile(new Ir.Reference("#1", "it"))));
}
