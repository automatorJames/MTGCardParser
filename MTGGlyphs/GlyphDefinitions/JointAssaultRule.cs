namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Joint Assault, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Joint Assault</exampledoc>
[Fallback]
public class JointAssaultRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if it's paired with a creature, that creature also gets +2/+2 until end of turn"];

    // The creature paired with the target, if any, also gets +2/+2 (Filters: PairedWith).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], With: [new Ir.PairedWith(new Ir.Reference("#1", "it"))])),
            2,
            2,
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
