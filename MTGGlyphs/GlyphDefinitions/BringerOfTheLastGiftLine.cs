namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bringer of the Last Gift, held whole with what it means.</summary>
/// <exampledoc>Bringer of the Last Gift</exampledoc>
[WholeLine]
public class BringerOfTheLastGiftLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, if you cast it, each player sacrifices all other creatures they control. then each player returns all creature cards from their graveyard that weren't put there this way to the battlefield"];

    // Each player's returned cards enter under their own (the owner's) control.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(new Ir.Reference(null, "they"))),
                    Other: true,
                    Binding: "#1")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature, Not(Ir.AffectedThisWay.PutIntoAGraveyardThisWay)],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                    Binding: "#2"),
                new("Battlefield"),
                UnderControlOf: Player(Ir.PlayerKind.OwnerOf))),
        new Ir.WasCast(ThisCard, You));
}
