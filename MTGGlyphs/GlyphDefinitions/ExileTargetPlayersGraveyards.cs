namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Exiling the graveyards of as many players as wanted: "exile any number of target players' graveyards".</summary>
/// <exampledoc>Stonespeaker Crystal</exampledoc>
/// <examplecapture>exile any number of target players' graveyards</examplecapture>
public class ExileTargetPlayersGraveyards : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["exile any number of target players' graveyards"];
}
