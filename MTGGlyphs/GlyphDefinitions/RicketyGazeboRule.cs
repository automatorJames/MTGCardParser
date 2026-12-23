namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rickety Gazebo, held whole with what it means.</summary>
/// <exampledoc>Rickety Gazebo</exampledoc>
[Fallback]
public class RicketyGazeboRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you unlock this door, mill four cards, then return up to two permanent cards from among them to your hand"];

    // Mill four, up to two permanent cards back.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.NamedEvent("UnlockThisDoor"),
        Steps(
            new Ir.Mill(You, 4),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [CardType.Permanent, Ir.AffectedThisWay.MilledThisWay]),
                    2,
                    true),
                new("Hand", You))));
}
