namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sephiroth, One-Winged Angel, held whole with what it means.</summary>
/// <exampledoc>Sephiroth, One-Winged Angel</exampledoc>
[Fallback]
public class SephirothOneWingedAngelRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["super nova — as this creature transforms into ", Nib.This, ", you get an emblem with \"whenever a creature dies, target opponent loses 1 life and you gain 1 life"];

    // The drain emblem on transforming.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "super nova",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["Transforms"]),
            new Ir.CreateEmblem(
                You,
                new Ir.TriggeredAbility(
                    new Ir.ObjectEvent(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])), ["Dies"]),
                    Steps(
                        new Ir.LoseLife(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"), 1),
                        new Ir.GainLife(You, 1))))));
}
