namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Phelia, Exuberant Shepherd, held whole with what it means.</summary>
/// <exampledoc>Phelia, Exuberant Shepherd</exampledoc>
[WholeLine]
public class PheliaExuberantShepherdLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever phelia attacks, exile up to one other target nonland permanent. at the beginning of the next end step, return that card to the battlefield under its owner's control. if it entered under your control, put a +1/+1 counter on phelia"];

    // As Hallowed Respite checks who controls it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent], [Not(CardType.Land)]), 1, true, true, "#1")),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                Steps(
                    new Ir.ChangeZone(
                        new Ir.Reference("#1", "that card"),
                        new("Battlefield"),
                        UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its"))),
                    new Ir.Conditional(
                        new Ir.Controls(You, new Ir.Reference("#1", "it")),
                        new Ir.PutCounters(ThisCard, new("+1/+1", 1)))))));
}
