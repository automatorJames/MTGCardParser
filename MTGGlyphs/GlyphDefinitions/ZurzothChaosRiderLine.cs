namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zurzoth, Chaos Rider, held whole with what it means.</summary>
/// <exampledoc>Zurzoth, Chaos Rider</exampledoc>
[WholeLine]
public class ZurzothChaosRiderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more devils you control attack one or more players, you and those players each draw a card, then discard a card at random"];

    // You and the one opponent.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CreatureType.Devil], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["AttacksAPlayer"]),
        Steps(
            new Ir.Draw(Player(Ir.PlayerKind.EachPlayer), 1),
            new Ir.Discard(Player(Ir.PlayerKind.EachPlayer), 1, AtRandom: true)));
}
