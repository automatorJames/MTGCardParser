namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Yusri, Fortune's Flame, held whole with what it means.</summary>
/// <exampledoc>Yusri, Fortune's Flame</exampledoc>
[WholeLine]
public class YusriFortunesFlameLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever yusri attacks, choose a number between 1 and 5. flip that many coins. for each flip you win, draw a card. for each flip you lose, yusri deals 2 damage to you. if you won five flips this way, you may cast spells from your hand this turn without paying their mana costs"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.ChooseEffect(You, ["Number"], Range: [1, 5]),
            new Ir.FlipCoin(You, Count: new Ir.Special("ChosenNumber")),
            new Ir.Draw(You, new Ir.Special("FlipsWon")),
            new Ir.ForEachOf(
                new Ir.DealDamage(ThisCard, [new(2, You)]),
                new Ir.Adjusted(new Ir.Special("ChosenNumber"), Adjustment: new Ir.Special("FlipsWon"), Minus: true)),
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.Special("FlipsWon"), Ir.Comparison.Equal, 5),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])),
                        "Hand",
                        true,
                        Duration: new Ir.ThisTurn()),
                    You))));
}
