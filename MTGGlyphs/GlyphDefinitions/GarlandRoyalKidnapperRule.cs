namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Garland, Royal Kidnapper, held whole with what it means.</summary>
/// <exampledoc>Garland, Royal Kidnapper</exampledoc>
[Fallback]
public class GarlandRoyalKidnapperRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent becomes the monarch, gain control of target creature that player controls for as long as they're the monarch"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "BecomesTheMonarch"),
        new Ir.GainControl(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#2"),
            new Ir.While(new Ir.HasDesignation(Player(Ir.PlayerKind.AnyOpponent), "Monarch"))));
}
