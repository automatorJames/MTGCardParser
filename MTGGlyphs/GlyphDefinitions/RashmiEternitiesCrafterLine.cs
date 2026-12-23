namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rashmi, Eternities Crafter, held whole with what it means.</summary>
/// <exampledoc>Rashmi, Eternities Crafter</exampledoc>
[WholeLine]
public class RashmiEternitiesCrafterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast your first spell each turn, reveal the top card of your library. you may cast it without paying its mana cost if it's a spell with lesser mana value. if you don't cast it, put it into your hand"];

    // One trigger: reveal the top card; if it's a nonland card with lesser mana value than the triggering spell (as it last was on the stack), you may cast it free; if you don't cast it, it goes to your hand.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [SpellOrdinal.First, SpellCountPeriod.EachTurn]))),
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1)),
            new Ir.Conditional(
                new Ir.IsKind(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                    [],
                    Qualified: new(Qualifiers: [Not(CardType.Land)], With: [new Ir.RelativeCharacteristic("ManaValue", Ir.Comparison.Less)])),
                new Ir.Optional(
                    new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), Free: true),
                    You)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "DidNot"),
                new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Hand", You)))));
}
