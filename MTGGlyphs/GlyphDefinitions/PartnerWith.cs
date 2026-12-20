namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"Partner with pippin, warden of isengard (when this creature enters, target player may put pippin into their hand from their library, then shuffle": a creature that fetches its named partner as it enters. Names can hold commas, so the name runs to the reminder or the line's end.</summary>
/// <exampledoc>Merry, Warden of Isengard</exampledoc>
/// <examplecapture>partner with pippin, warden of isengard (when this creature enters, target player may put pippin into their hand from their library, then shuffle</examplecapture>
public class PartnerWith : Glyph
{
    public override Nib[] Nibs => ["partner with", Pattern(@"[^\s,()]+(?:,? [^\s,()]+)*"), Prop(Reminder)];

    [Optional]
    [RegexPattern(@"\(when this creature enters, target player may put [^()]+ into their hand from their library, then shuffle")]
    public bool? Reminder { get; set; }
}
