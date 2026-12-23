namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Laccolith Rig, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Laccolith Rig</exampledoc>
[Fallback]
public class LaccolithRigRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, the first creature assigns no combat damage this turn"];

    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.OutcomeCondition(You, "Did"),
        new Ir.AssignsNoCombatDamage(new Ir.Reference("#1", "it", "creature"), new Ir.ThisTurn()));
}
