namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Volrath's Shapeshifter, held whole with what it means.</summary>
/// <exampledoc>Volrath's Shapeshifter</exampledoc>
[WholeLine]
public class VolrathsShapeshifterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as the top card of your graveyard is a creature card, this creature has the full text of that card and has the text \"{2}: discard a card.\" (this creature has that card's name, mana cost, color, types, abilities, power, and toughness"];

    public override Joiner Joiner => Joiner.None;

    // A copy of the top card of your graveyard while it's a creature card, with {2}: discard a card.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.BecomeCopy(
            ThisCard,
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Graveyard", You)),
                1),
            "Becomes",
            Exceptions: [new Ir.GrantAbility(ThisCard, new Ir.ActivatedAbility([new Ir.PayMana(["{2}"])], new Ir.Discard(You, 1)))]),
        new Ir.IsKind(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Graveyard", You)),
                1),
            [CardType.Creature]));
}
