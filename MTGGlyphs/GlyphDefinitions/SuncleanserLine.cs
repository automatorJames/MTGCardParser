namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Suncleanser, held whole with what it means.</summary>
/// <exampledoc>Suncleanser</exampledoc>
[WholeLine]
public class SuncleanserLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• target opponent loses all counters. that player can't get counters for as long as this creature remains on the battlefield"];

    // An opponent's counters off, and none for them while Suncleanser remains.
    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.RemoveCounters(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new(null, new Ir.Special("All"))),
            new Ir.PlayerCant(
                new Ir.Reference("#1", "that player"),
                "GetCounters",
                new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "OnTheBattlefield"))))));
}
