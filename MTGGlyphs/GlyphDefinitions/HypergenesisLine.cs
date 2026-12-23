namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hypergenesis, held whole with what it means.</summary>
/// <exampledoc>Hypergenesis</exampledoc>
[WholeLine]
public class HypergenesisLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["starting with you, each player may put an artifact, creature, enchantment, or land card from their hand onto the battlefield. repeat this process until no one puts a card onto the battlefield"];

    // Eureka without battles or planeswalkers.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.Optional(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Artifact, CardType.Creature, CardType.Enchantment, CardType.Land],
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
