namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Spikeshell Harrier, held whole with what it means.</summary>
/// <exampledoc>Spikeshell Harrier</exampledoc>
[WholeLine]
public class SpikeshellHarrierLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, return target creature or vehicle an opponent controls to its owner's hand. if that opponent's speed is greater than each other player's speed, reduce that opponent's speed by 1. this effect can't reduce their speed below 1"];

    // ETB: bounce target creature or Vehicle an opponent controls; if that opponent's speed is strictly highest, reduce it by 1 (min 1).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature, new("Vehicle", "ArtifactType")], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
                new("Hand", Player(Ir.PlayerKind.OwnerOf))),
            new Ir.KeywordAction([new("ReduceSpeedByOneToMinOne")])));
}
