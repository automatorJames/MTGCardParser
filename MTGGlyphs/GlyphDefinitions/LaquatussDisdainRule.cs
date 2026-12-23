namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Laquatus's Disdain, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Laquatus's Disdain</exampledoc>
[Fallback]
public class LaquatussDisdainRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target spell cast from a graveyard"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.CounterSpell(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell], With: [new Ir.CastFrom(new("Graveyard"))]))));
}
