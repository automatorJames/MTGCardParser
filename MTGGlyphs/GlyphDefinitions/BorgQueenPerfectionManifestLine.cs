namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Borg Queen, Perfection Manifest, held whole with what it means.</summary>
/// <exampledoc>Borg Queen, Perfection Manifest</exampledoc>
[WholeLine]
public class BorgQueenPerfectionManifestLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when borg queen enters, assimilate target creature card from an opponent's graveyard. (put it onto the battlefield under your control with a +1/+1 counter. it's a borg artifact creature and loses all other creature types"];

    // What assimilate says.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#1"),
                new("Battlefield"),
                UnderControlOf: You,
                With: [new Ir.PutCounters(new Ir.Reference("#1", "it"), new("+1/+1", 1))]),
            new Ir.Animate(new Ir.Reference("#1", "it"), Subtypes: ["Borg"], Types: ["Artifact", "Creature"])));
}
