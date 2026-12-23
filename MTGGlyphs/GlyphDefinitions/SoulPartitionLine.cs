namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Soul Partition, held whole with what it means.</summary>
/// <exampledoc>Soul Partition</exampledoc>
[WholeLine]
public class SoulPartitionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target nonland permanent. for as long as that card remains exiled, its owner may play it. a spell cast by an opponent this way costs {2} more to cast"];

    // Exile target nonland permanent; while it remains exiled its owner may play it, paying {2} more if that owner is an opponent.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent], [Not(CardType.Land)]), Binding: "#1")),
            new Ir.Conditional(
                new Ir.CountCondition(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["Exiled"]), "ThisWay"))],
                            Zone: new("Exile", Player(Ir.PlayerKind.EachOpponent)))),
                    Ir.Comparison.GreaterOrEqual,
                    1),
                new Ir.PlayCard(
                    new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                    Duration: new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "Exiled"))),
                    Extra: new Ir.PayMana(["{2}"])),
                new Ir.PlayCard(
                    new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                    Duration: new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "Exiled")))))));
}
