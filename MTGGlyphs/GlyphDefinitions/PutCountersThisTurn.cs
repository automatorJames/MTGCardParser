namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Counters you put on something in the turn: "you've put one or more +1/+1 counters on a creature this turn".</summary>
/// <exampledoc>Sigardian Paladin</exampledoc>
/// <examplecapture>you've put one or more +1/+1 counters on a creature this turn</examplecapture>
[Dependent]
public class PutCountersThisTurn : Glyph
{
    public override Nib[] Nibs => ["you've put", Prop(Counters), "on", Prop(Holder), "this turn"];

    public Counters Counters { get; set; }

    public OneOf<Subject, ShortName> Holder { get; set; }
}
