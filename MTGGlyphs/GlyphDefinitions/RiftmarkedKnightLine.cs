namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Riftmarked Knight, held whole with what it means.</summary>
/// <exampledoc>Riftmarked Knight</exampledoc>
[WholeLine]
public class RiftmarkedKnightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when the last time counter is removed from this card while it's exiled, create a 2/2 black knight creature token with flanking, protection from white, and haste"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.NamedEvent("LastCounterRemoved"),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Knight"],
                ["Black"],
                2,
                2,
                Keywords: [new("Flanking"), new("Protection", Parameter: "white"), new("Haste")]),
            1),
        new Ir.IsInZone(ThisCard, new("Exile")));
}
