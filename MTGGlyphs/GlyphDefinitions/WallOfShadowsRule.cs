namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wall of Shadows, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wall of Shadows</exampledoc>
[Fallback]
public class WallOfShadowsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can't be the target of spells that can target only walls or of abilities that can target only walls"];

    // Not a legal target for a slot that can target only walls.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantBeTargeted(ThisCard, ["SpellsOrAbilities"], ByQualifiers: [new("Wall", Vocabulary: "TargetingOnly")]));
}
