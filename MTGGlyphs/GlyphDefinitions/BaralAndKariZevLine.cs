namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Baral and Kari Zev, held whole with what it means.</summary>
/// <exampledoc>Baral and Kari Zev</exampledoc>
[WholeLine]
public class BaralAndKariZevLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast your first instant or sorcery spell each turn, you may cast a spell with lesser mana value that shares a card type with it from your hand without paying its mana cost. if you don't, create first mate ragavan, a legendary 2/1 red monkey pirate creature token. it gains haste until end of turn"];

    // You may cast a spell from your hand with lesser mana value than the triggering spell that shares a card type with it, free; if you don't, create Ragavan and it gains haste until end of turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [SpellOrdinal.First, SpellCountPeriod.EachTurn],
                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]))),
        Steps(
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Spell],
                            [CastFrom.Hand],
                            With: [
                                new Ir.RelativeCharacteristic("ManaValue", Ir.Comparison.Less),
                                new Ir.SharesCharacteristic("CardType", new Ir.Reference(null, "it"))]),
                        1),
                    Free: true),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "DidNot"),
                Steps(
                    new Ir.CreateTokens(
                        new Ir.TokenSpec(["Creature"], ["Monkey", "Pirate"], ["Red"], 2, 1, "first mate ragavan", Legendary: true),
                        1),
                    new Ir.Pump(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                        Keywords: [new("Haste")],
                        Duration: new Ir.UntilPhase(new("EndOfTurn")))))));
}
