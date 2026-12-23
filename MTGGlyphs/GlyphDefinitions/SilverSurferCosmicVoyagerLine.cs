namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Silver Surfer, Cosmic Voyager, held whole with what it means.</summary>
/// <exampledoc>Silver Surfer, Cosmic Voyager</exampledoc>
[WholeLine]
public class SilverSurferCosmicVoyagerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when silver surfer enters, exile any number of other target permanents you control. return those cards to the battlefield under their owner's control at the beginning of the next end step. if a land enters this way, it enters tapped"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Permanent], [CountSuffix.Other], YouControl),
                    new Ir.Special("AnyNumber"),
                    Binding: "#2")),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")),
                    States: ["LandsTapped"]))));
}
