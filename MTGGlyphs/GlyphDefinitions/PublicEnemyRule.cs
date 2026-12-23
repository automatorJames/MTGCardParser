namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Public Enemy, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Public Enemy</exampledoc>
[Fallback]
public class PublicEnemyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["all creatures attack enchanted creature's controller each combat if able"];

    // The required defender (enchanted creature's controller) is not represented.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MustCombat(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])), ["Attack"], "EachCombat"));
}
