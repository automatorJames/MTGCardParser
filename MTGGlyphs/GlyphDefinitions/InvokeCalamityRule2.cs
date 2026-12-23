namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Invoke Calamity, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Invoke Calamity</exampledoc>
[Fallback]
public class InvokeCalamityRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if those spells would be put into your graveyard, exile them instead"];

    // Cast up to two instants/sorceries (total MV 6 or less) from graveyard and hand free; exile them after; exile this.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(new Ir.Reference(null, "SpellCastThisWay"), ["IsPutIntoAGraveyard"]),
            new Ir.Exile(new Ir.Reference(null, "it"))));
}
