namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Illusionary Mask, held whole with what it means.</summary>
/// <exampledoc>Illusionary Mask</exampledoc>
[WholeLine]
public class IllusionaryMaskLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}: you may choose a creature card in your hand whose mana cost could be paid by some amount of, or all of, the mana you spent on {x}. if you do, you may cast that card face down as a 2/2 creature spell without paying its mana cost. if the creature that spell becomes as it resolves has not been turned face up and would assign or deal damage, be dealt damage, or become tapped, instead it's turned face up and assigns or deals damage, is dealt damage, or becomes tapped. activate only as a sorcery"];

    // {X}: cast a creature card from your hand the mana spent could pay for face down as a free 2/2; it turns face up as it would tap or deal or be dealt damage.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility([new Ir.PayMana(["{x}"])], new Ir.CastFaceDownWithinManaSpent()),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
