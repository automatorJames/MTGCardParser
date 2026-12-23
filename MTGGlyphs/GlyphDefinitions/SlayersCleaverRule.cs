namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Slayer's Cleaver, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Slayer's Cleaver</exampledoc>
[Fallback]
public class SlayersCleaverRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature gets +3/+1 and must be blocked by an eldrazi if able"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])), 3, 1),
            new Ir.MustBlock(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Eldrazi])),
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])))));
}
