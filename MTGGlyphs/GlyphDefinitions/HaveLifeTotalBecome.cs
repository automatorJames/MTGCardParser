namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Having a life total become an amount: "have your life total become the number of charge counters on this artifact".</summary>
/// <exampledoc>Eternity Vessel</exampledoc>
/// <examplecapture>have your life total become the number of charge counters on this artifact</examplecapture>
public class HaveLifeTotalBecome : Glyph, IPredicate
{
    public override Nib[] Nibs => ["have", Prop(Change)];

    public LifeTotalBecomes Change { get; set; }
}
