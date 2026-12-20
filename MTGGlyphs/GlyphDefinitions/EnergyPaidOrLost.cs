namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The energy a player has paid or lost this turn, counted: "{e} (energy counter) you've paid or lost this turn" (after "for each").</summary>
/// <exampledoc>Blaster Hulk</exampledoc>
/// <examplecapture>{e} (energy counter) you've paid or lost this turn</examplecapture>
[Dependent]
public class EnergyPaidOrLost : Glyph
{
    public override Nib[] Nibs => ["{e}", Opt("(energy counter)"), "you've paid or lost this turn"];
}
