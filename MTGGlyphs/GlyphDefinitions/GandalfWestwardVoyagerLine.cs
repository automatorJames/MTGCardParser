namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gandalf, Westward Voyager, held whole with what it means.</summary>
/// <exampledoc>Gandalf, Westward Voyager</exampledoc>
[WholeLine]
public class GandalfWestwardVoyagerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell with mana value 5 or greater, each opponent reveals the top card of their library. if any of those cards shares a card type with that spell, copy that spell, you may choose new targets for the copy, and each opponent draws a card. otherwise, you draw a card. (a copy of a permanent spell becomes a token"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [new Ir.CharacteristicBound(["ManaValue"], 5, Ir.Comparison.GreaterOrEqual)]),
                Binding: "#1")),
        Steps(
            new Ir.Reveal(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.EachOpponent))),
                    1,
                    Binding: "#2")),
            new Ir.Conditional(
                new Ir.IsKind(
                    new Ir.Reference("#revealed", "it"),
                    [Ir.ObjectKind.Card],
                    Qualified: new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#1", "that spell"))])),
                Steps(
                    new Ir.CopySpell(new Ir.Reference("#1", "that spell")),
                    new Ir.Optional(
                        new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                        You),
                    new Ir.Draw(Player(Ir.PlayerKind.EachOpponent), 1)),
                new Ir.Draw(You, 1))));
}
