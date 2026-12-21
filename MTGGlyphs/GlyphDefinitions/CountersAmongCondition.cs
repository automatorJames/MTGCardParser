namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A number of counters spread over a group, as a condition: "there are thirty or more counters among artifacts and creatures you control", "there are four or more lore counters among sagas you control" - every counter of the group's members together. (Counters "on" one permanent are CountersThere's.)</summary>
/// <exampledoc>Lux Artillery</exampledoc>
/// <examplecapture>there are thirty or more counters among artifacts and creatures you control</examplecapture>
[Dependent]
public class CountersAmongCondition : Glyph
{
    public override Nib[] Nibs => ["there are", Prop(Count), Prop(CounterType), Plural("counter"), "among", Prop(Group)];

    public OneOf<AtLeastCount, AtLeastQuantity> Count { get; set; }
    [Optional]
    public CounterType? CounterType { get; set; }
    public Permanents Group { get; set; }
}
