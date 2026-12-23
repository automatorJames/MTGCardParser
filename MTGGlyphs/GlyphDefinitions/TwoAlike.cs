namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two things done to the same amount, said once: "draw cards and lose life equal to the number of counters removed this way", "loses life and discards cards equal to the number of permanents they control".</summary>
/// <exampledoc>Eventide's Shadow</exampledoc>
/// <examplecapture>draw cards and lose life equal to the number of counters removed this way</examplecapture>
public class TwoAlike : Glyph, IPredicate
{
    public override Nib[] Nibs => [Prop(First), "and", Prop(Second), Prop(Amount)];

    public TalliedAction First { get; set; }

    public TalliedAction Second { get; set; }

    public EqualTo Amount { get; set; }
}
