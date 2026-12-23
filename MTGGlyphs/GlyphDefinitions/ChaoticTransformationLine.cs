namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Chaotic Transformation, held whole with what it means.</summary>
/// <exampledoc>Chaotic Transformation</exampledoc>
[WholeLine]
public class ChaoticTransformationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile up to one target artifact, up to one target creature, up to one target enchantment, up to one target planeswalker, and/or up to one target land. for each permanent exiled this way, its controller reveals cards from the top of their library until they reveal a card that shares a card type with it, puts that card onto the battlefield, then shuffles"];

    // Exile up to one of each permanent type; each controller reveals until a card sharing a type and puts it onto the battlefield.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Artifact]), 1, true, Binding: "#1")),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#1", "it"))],
                            Zone: new("Exile")))),
                Steps(
                    new Ir.RevealUntil(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "it")),
                        "Reveal",
                        new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                        new Ir.PlayerAction(
                            new Ir.Reference(null, "they"),
                            "Reveal",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#1", "it"))])))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#1", "it"))])),
                        new("Battlefield"),
                        UnderControlOf: Player(Ir.PlayerKind.OwnerOf)),
                    new Ir.Shuffle(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "it"))))),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 1, true, Binding: "#2")),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "it"))],
                            Zone: new("Exile")))),
                Steps(
                    new Ir.RevealUntil(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "it")),
                        "Reveal",
                        new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                        new Ir.PlayerAction(
                            new Ir.Reference(null, "they"),
                            "Reveal",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#2", "it"))])))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#2", "it"))])),
                        new("Battlefield"),
                        UnderControlOf: Player(Ir.PlayerKind.OwnerOf)),
                    new Ir.Shuffle(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "it"))))),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Enchantment]), 1, true, Binding: "#3")),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#3", "it"))],
                            Zone: new("Exile")))),
                Steps(
                    new Ir.RevealUntil(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#3", "it")),
                        "Reveal",
                        new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                        new Ir.PlayerAction(
                            new Ir.Reference(null, "they"),
                            "Reveal",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#3", "it"))])))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#3", "it"))])),
                        new("Battlefield"),
                        UnderControlOf: Player(Ir.PlayerKind.OwnerOf)),
                    new Ir.Shuffle(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#3", "it"))))),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Planeswalker]), 1, true, Binding: "#4")),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#4", "it"))],
                            Zone: new("Exile")))),
                Steps(
                    new Ir.RevealUntil(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#4", "it")),
                        "Reveal",
                        new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                        new Ir.PlayerAction(
                            new Ir.Reference(null, "they"),
                            "Reveal",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#4", "it"))])))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#4", "it"))])),
                        new("Battlefield"),
                        UnderControlOf: Player(Ir.PlayerKind.OwnerOf)),
                    new Ir.Shuffle(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#4", "it"))))),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Land]), 1, true, Binding: "#5")),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#5", "it"))],
                            Zone: new("Exile")))),
                Steps(
                    new Ir.RevealUntil(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#5", "it")),
                        "Reveal",
                        new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                        new Ir.PlayerAction(
                            new Ir.Reference(null, "they"),
                            "Reveal",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#5", "it"))])))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#5", "it"))])),
                        new("Battlefield"),
                        UnderControlOf: Player(Ir.PlayerKind.OwnerOf)),
                    new Ir.Shuffle(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#5", "it")))))));
}
