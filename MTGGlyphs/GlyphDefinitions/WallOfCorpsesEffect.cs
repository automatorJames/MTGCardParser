namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Wall of Corpses, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wall of Corpses</exampledoc>
[Dependent]
public class WallOfCorpsesEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target creature this creature is blocking"];

    public Ir.IrNode Means => new Ir.Destroy(
        new Ir.ObjectSelector(
            Ir.Quantifier.Target,
            new([CardType.Creature], With: [new Ir.InCombatWith(ThisCard, "BlockedBy")]),
            Binding: "#1"));
}
