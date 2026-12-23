namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Possibility Storm, held whole with what it means.</summary>
/// <exampledoc>Possibility Storm</exampledoc>
[WholeLine]
public class PossibilityStormLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player casts a spell from their hand, that player exiles it, then exiles cards from the top of their library until they exile a card that shares a card type with it. that player may cast that card without paying its mana cost. then they put all cards exiled with this enchantment on the bottom of their library in a random order"];

    // Each spell from hand traded for one sharing a card type.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyPlayer),
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [new Ir.CastFrom(new("Hand", Player(Ir.PlayerKind.ThatPlayer)))]))),
        Steps(
            new Ir.Exile(new Ir.Reference(null, "it", "spell")),
            new Ir.RevealUntil(
                Player(Ir.PlayerKind.ThatPlayer),
                "Exile",
                new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                new Ir.PlayerAction(
                    Player(Ir.PlayerKind.ThatPlayer),
                    "Exile",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference(null, "it", "spell"))]),
                        1,
                        Binding: "#all"))),
            new Ir.Optional(
                new Ir.PlayCard(
                    Player(Ir.PlayerKind.ThatPlayer),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.SharesCharacteristic("CardType", new Ir.Reference(null, "it", "spell")),
                                new Ir.Related(Ir.Relation.Among, new Ir.Reference("#all", "the exiled cards"))],
                            Zone: new("Exile")),
                        1),
                    Free: true),
                Player(Ir.PlayerKind.ThatPlayer)),
            new Ir.ChangeZone(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#all", "the exiled cards"))],
                                Zone: new("Exile")))]),
                new("Library", Player(Ir.PlayerKind.ThatPlayer), "Bottom", "RandomOrder"))));
}
