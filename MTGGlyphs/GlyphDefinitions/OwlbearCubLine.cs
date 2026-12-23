namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Owlbear Cub, held whole with what it means.</summary>
/// <exampledoc>Owlbear Cub</exampledoc>
[WholeLine]
public class OwlbearCubLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["mama's coming — whenever this creature attacks a player who controls eight or more lands, look at the top eight cards of your library. you may put a creature card from among them onto the battlefield tapped and attacking that player. put the rest on the bottom of your library in a random order"];

    // Winota's shape; the player attacked is the defending player in a two-player game, and the creature put onto the battlefield attacks them.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "mama's coming",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["AttacksAPlayer"]),
            Steps(
                new Ir.LookAt(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        8)),
                new Ir.Optional(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Creature],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                            1),
                        new("Battlefield"),
                        true,
                        States: ["Attacking"]),
                    You),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                    new("Library", You, "Bottom", "RandomOrder"))),
            new Ir.Controls(
                Player(Ir.PlayerKind.DefendingPlayer),
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land]), new Ir.Bound(8, Ir.Comparison.GreaterOrEqual)))));
}
