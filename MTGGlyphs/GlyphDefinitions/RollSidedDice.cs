namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rolling dice named by their sides: "roll x six-sided dice", "roll a six-sided die". Those of <see cref="RollDie"/> are named by letter.</summary>
/// <exampledoc>Clown Car</exampledoc>
/// <examplecapture>roll x six-sided dice</examplecapture>
public class RollSidedDice : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Pattern("rolls?"), Prop(Count), Prop(Sides), Pattern("dice|die")];

    public Quantity Count { get; set; }

    public DieSides Sides { get; set; }
}
