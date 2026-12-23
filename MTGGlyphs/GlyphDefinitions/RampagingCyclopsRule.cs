namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rampaging Cyclops, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rampaging Cyclops</exampledoc>
[Fallback]
public class RampagingCyclopsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature gets -2/-0 as long as two or more creatures are blocking it"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, -2, 0),
        new Ir.CompareCount(
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], With: [new Ir.InCombatWith(ThisCard, "Blocking")]))),
            Ir.Comparison.GreaterOrEqual,
            2));
}
