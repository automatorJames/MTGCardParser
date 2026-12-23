namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Siren's Call, held whole with what it means.</summary>
/// <exampledoc>Siren's Call</exampledoc>
[WholeLine]
public class SirensCallLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of the next end step, destroy all non-wall creatures that player controls that didn't attack this turn. ignore this effect for each creature the player didn't control continuously since the beginning of the turn"];

    // A delayed trigger set up by the spell (not a trigger of the card): at the next end step, destroy the active player's non-wall creatures that didn't attack this turn and that they controlled continuously since the turn began.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Delayed(
            new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        [Not(CreatureType.Wall), new("ControlledSinceBeginningOfTurn", Vocabulary: "History")],
                        new(Player(Ir.PlayerKind.ActivePlayer)),
                        [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["DidntAttack"]), "ThisTurn"))]),
                    Binding: "#2"))));
}
