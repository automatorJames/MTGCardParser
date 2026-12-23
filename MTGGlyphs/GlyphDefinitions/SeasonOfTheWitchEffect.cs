namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Season of the Witch, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Season of the Witch</exampledoc>
[Dependent]
public class SeasonOfTheWitchEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy all untapped creatures that didn't attack this turn, except for creatures that couldn't attack"];

    // Untapped creatures that didn't attack this turn but could have (CouldAttack: among the creatures that could be declared as attackers, AttackersAvailable).
    public Ir.IrNode Means => new Ir.Destroy(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [CardType.Creature],
                [TapState.Untapped],
                With: [
                    new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["DidntAttack"]), "ThisTurn")),
                    new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["CouldAttack"]), "ThisTurn"))]),
            Binding: "#1"));
}
