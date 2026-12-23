namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Spending mana on a cost with a symbol in it: "pay a cost that contains {c}".</summary>
/// <exampledoc>Cultivator Drone</exampledoc>
/// <examplecapture>pay a cost that contains {c}</examplecapture>
[Dependent]
public class PayCostContainingUse : Glyph
{
    public override Nib[] Nibs => [Opt("to"), "pay a cost that contains", Prop(Symbol)];

    public ManaCost Symbol { get; set; }
}
