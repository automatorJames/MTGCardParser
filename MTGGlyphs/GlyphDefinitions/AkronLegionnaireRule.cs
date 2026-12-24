namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Akron Legionnaire, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Akron Legionnaire</exampledoc>
[Fallback]
public class AkronLegionnaireRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["except for creatures named", Nib.This, "and artifact creatures, creatures you control can't attack"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    [Not(Ir.Distinction.NamedThis), Not(CardType.Artifact)],
                    YouControl)),
            ["Attack"]));
}
