namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"with a number of +1/+1 counters on it equal to the amount of mana spent to cast it", "with a number of loyalty counters on him equal to the number of lands you control": counters a permanent enters with, their count given after them. Its own glyph rather than a form of EntersWithCounters, whose patterns an "equal to" amount would multiply.</summary>
/// <exampledoc>Marath, Will of the Wild</exampledoc>
/// <examplecapture>with a number of +1/+1 counters on it equal to the amount of mana spent to cast it</examplecapture>
[Dependent]
public class EntersWithNumberOfCounters : Glyph
{
    public override Nib[] Nibs => ["with a number of", Prop(Additional), Prop(Kind), Plural("counter"), Alt("on it", "on them", "on him", "on her"), Prop(Amount)];

    [RegexPattern("additional")]
    public bool Additional { get; set; }
    public CounterType Kind { get; set; }
    public EqualTo Amount { get; set; }
}
