namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Total War, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Total War</exampledoc>
[Fallback]
public class TotalWarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player attacks with one or more creatures, destroy all untapped non-wall creatures that player controls that didn't attack, except for creatures the player hasn't controlled continuously since the beginning of the turn"];

    // Whenever a player attacks, destroy their untapped non-wall creatures that didn't attack, except those they haven't controlled continuously since the turn began.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            Player(Ir.PlayerKind.AnyPlayer),
            "AttackedWith",
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), new Ir.Special("OneOrMore"), Binding: "#1")),
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    [TapState.Untapped, Not(CreatureType.Wall), new("ControlledSinceBeginningOfTurn", Vocabulary: "History")],
                    new(new Ir.Reference(null, "that player")),
                    [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["DidntAttack"]), "ThisTurn"))]),
                Binding: "#2")));
}
