namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The Partner keyword with its Commander reminder text, "partner (you can have two commanders if both have partner": a Commander pairing ability (see <see cref="CommanderPairing"/>), meaning nothing outside a Commander game.</summary>
/// <exampledoc>Sakashima of a Thousand Faces</exampledoc>
/// <examplecapture>partner (you can have two commanders if both have partner</examplecapture>
public class PartnerWithReminder : Glyph
{
    public override Nib[] Nibs => ["partner", Prop(Reminder)];

    public CommanderPairingReminder Reminder { get; set; }
}
