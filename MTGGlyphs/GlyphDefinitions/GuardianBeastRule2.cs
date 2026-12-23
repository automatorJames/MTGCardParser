namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Guardian Beast, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Guardian Beast</exampledoc>
[Fallback]
public class GuardianBeastRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this effect doesn't remove auras already attached to those artifacts"];

    // As long as this creature is untapped, noncreature artifacts you control have indestructible, can't be enchanted, and other players can't gain control of them.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], [Not(CardType.Creature)], YouControl)),
            ["BeEnchanted", "BeGainedControlOfByOpponents"]),
        new Ir.ObjectIs(ThisCard, [TapState.Untapped], Tense: "Is"));
}
