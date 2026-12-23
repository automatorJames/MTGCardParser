namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Goliath Hatchery, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Goliath Hatchery</exampledoc>
/// <examplecapture>if an opponent has three or more poison counters, choose a creature you control, then draw cards equal to its total toxic value</examplecapture>
[Dependent]
public class GoliathHatcheryEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if an opponent has three or more poison counters, choose a creature you control, then draw cards equal to its total toxic value"];

    // Corrupted: choose a creature you control, draw cards equal to its total toxic.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.HasCountersCondition(
            Player(Ir.PlayerKind.AnyOpponent),
            new("poison", new Ir.Bound(3, Ir.Comparison.GreaterOrEqual))),
        Steps(
            new Ir.ChooseCards(
                You,
                1,
                new([CardType.Creature], Controller: YouControl),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))),
            new Ir.Draw(You, new Ir.Special("TotalToxicValue"))));
}
