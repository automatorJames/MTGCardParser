namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Legion's End, held whole with what it means.</summary>
/// <exampledoc>Legion's End</exampledoc>
[WholeLine]
public class LegionsEndLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target creature an opponent controls with mana value 2 or less and all other creatures that player controls with the same name as that creature. then that player reveals their hand and exiles all cards with that name from their hand and graveyard"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [CardType.Creature],
                                Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.AnyOpponent, Binding: "#2")),
                                With: [new Ir.CharacteristicBound(["ManaValue"], 2, Ir.Comparison.LessOrEqual)]),
                            Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Creature],
                                Controller: new(
                                    new Ir.PlayerSelector(
                                        Ir.PlayerKind.ControllerOf,
                                        new Ir.Reference("#1", "that creature", "creature"))),
                                With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that creature"))]),
                            Other: true)])),
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature", "creature")),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        Zone: new(
                            "Hand",
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature", "creature")))))),
            new Ir.Exile(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that creature"))],
                                Zone: new(
                                    "Hand",
                                    new Ir.PlayerSelector(
                                        Ir.PlayerKind.ControllerOf,
                                        new Ir.Reference("#1", "that creature", "creature"))))),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that creature"))],
                                Zone: new(
                                    "Graveyard",
                                    new Ir.PlayerSelector(
                                        Ir.PlayerKind.ControllerOf,
                                        new Ir.Reference("#1", "that creature", "creature")))))]))));
}
