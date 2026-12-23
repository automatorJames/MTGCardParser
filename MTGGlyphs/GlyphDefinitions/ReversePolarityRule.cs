namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Reverse Polarity, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Reverse Polarity</exampledoc>
[Fallback]
public class ReversePolarityRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you gain x life, where x is twice the damage dealt to you so far this turn by artifacts"];

    // This turn's damage to you from sources that are artifacts.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.GainLife(
            You,
            new Ir.Scaled(
                new Ir.DamageOrLifeTotal(
                    "Damage",
                    "Dealt",
                    You,
                    "ThisTurn",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact]))),
                "Twice")));
}
