namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ryan Sinclair, held whole with what it means.</summary>
/// <exampledoc>Ryan Sinclair</exampledoc>
[WholeLine]
public class RyanSinclairLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ryan attacks, exile cards from the top of your library until you exile a nonland card. you may cast the exiled card without paying its mana cost if it's a spell with mana value less than or equal to ryan's power. put the exiled cards not cast this way on the bottom of your library in a random order"];

    // As Bre of Clan Stoutarm.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.RevealUntil(
                You,
                "Exile",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Exile",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)]), Binding: "#1"))),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Not(CardType.Land)])),
                        "ManaValue"),
                    Ir.Comparison.LessOrEqual,
                    new Ir.CharacteristicOf(ThisCard, "Power")),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Not(CardType.Land)])),
                        Free: true),
                    You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay], Zone: new("Exile"))),
                new("Library", You, "Bottom", "Random"))));
}
