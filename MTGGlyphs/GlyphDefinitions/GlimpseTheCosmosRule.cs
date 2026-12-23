namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Glimpse the Cosmos, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Glimpse the Cosmos</exampledoc>
[Fallback]
public class GlimpseTheCosmosRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you cast this card this way and it would be put into your graveyard, exile it instead"];

    // Cast from the graveyard for {U} while you control a giant; exiled after.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(new Ir.Reference(null, "SpellCastThisWay"), ["IsPutIntoAGraveyard"]),
            new Ir.Exile(new Ir.Reference(null, "it"))));
}
