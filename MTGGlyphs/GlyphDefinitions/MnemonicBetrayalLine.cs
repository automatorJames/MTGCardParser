namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mnemonic Betrayal, held whole with what it means.</summary>
/// <exampledoc>Mnemonic Betrayal</exampledoc>
[WholeLine]
public class MnemonicBetrayalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile all opponents' graveyards. you may cast spells from among those cards this turn, and mana of any type can be spent to cast them. at the beginning of the next end step, if any of those cards remain exiled, return them to their owners' graveyards"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.EachOpponent))),
                    Binding: "#1")),
            new Ir.MayPlayFrom(
                You,
                [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card])))],
                new("Exile"),
                Duration: new Ir.ThisTurn(),
                Among: new Ir.Reference("#1", "those cards")),
            new Ir.SpendManaAsThough(You, AsThough: "Type", For: [new("Cast", new Ir.Reference("#1", "those cards"))]),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards"))],
                            Zone: new("Exile"))),
                    new("Graveyard", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")))))));
}
