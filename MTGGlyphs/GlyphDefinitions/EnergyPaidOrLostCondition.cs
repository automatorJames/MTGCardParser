namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An amount of energy paid or lost this turn, as a condition: "you've paid or lost four or more {e} this turn".</summary>
/// <exampledoc>Izzet Generatorium</exampledoc>
/// <examplecapture>you've paid or lost four or more {e} this turn</examplecapture>
[Dependent]
public class EnergyPaidOrLostCondition : Glyph
{
    public override Nib[] Nibs => ["you've paid or lost", Prop(Count), "{e} this turn"];

    public AtLeastCount Count { get; set; }
}
