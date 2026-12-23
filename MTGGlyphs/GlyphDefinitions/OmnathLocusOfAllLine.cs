namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Omnath, Locus of All, held whole with what it means.</summary>
/// <exampledoc>Omnath, Locus of All</exampledoc>
[WholeLine]
public class OmnathLocusOfAllLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your first main phase, look at the top card of your library. you may reveal that card if it has three or more colored mana symbols in its mana cost. if you do, add three mana in any combination of its colors and put it into your hand. if you don't reveal it, put it into your hand"];

    // Look at the top card; with three or more colored symbols you may reveal it for three mana of its colors; it goes to your hand.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("FirstMainPhase", "Beginning", You)),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#2")),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.TotalOf(new Ir.Reference("#2", "that card"), "ColoredManaSymbols"),
                    Ir.Comparison.GreaterOrEqual,
                    3),
                new Ir.Optional(
                    Steps(
                        new Ir.Reveal(You, new Ir.Reference("#2", "that card")),
                        new Ir.AddMana([new Ir.ManaChoice(3, "AnyCombination", Producer: new Ir.Reference("#2", "that card"))])),
                    You)),
            new Ir.ChangeZone(new Ir.Reference("#2", "that card"), new("Hand"))));
}
