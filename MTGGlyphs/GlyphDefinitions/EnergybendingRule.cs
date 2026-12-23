namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Energybending, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Energybending</exampledoc>
[TokenizationOrder(-9)]
public class EnergybendingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["lands you control gain all basic land types until end of turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.BecomesAspect(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)),
            [TypeDesignation.EveryBasicLandType],
            true,
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
