namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Eureka, held whole with what it means.</summary>
/// <exampledoc>Eureka</exampledoc>
[WholeLine]
public class EurekaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["starting with you, each player may put a permanent card from their hand onto the battlefield. repeat this process until no one puts a card onto the battlefield"];

    // Starting with you, each player may put a permanent card from hand onto the battlefield; repeat until no one puts a card onto the battlefield.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.Optional(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [
                                    CardType.Artifact,
                                    CardType.Battle,
                                    CardType.Creature,
                                    CardType.Enchantment,
                                    CardType.Land,
                                    CardType.Planeswalker],
                                Zone: new("Hand", You))),
                        new("Battlefield")),
                    You)),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Permanent]))),
                    Ir.Comparison.Greater,
                    0),
                new Ir.Repeat())));
}
