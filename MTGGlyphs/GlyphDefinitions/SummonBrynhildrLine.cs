namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Summon: Brynhildr, held whole with what it means.</summary>
/// <exampledoc>Summon: Brynhildr</exampledoc>
[WholeLine]
public class SummonBrynhildrLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — chain — exile the top card of your library. during any turn you put a lore counter on this saga, you may play that card"];

    // Exile your top card, playable in any turn this saga gets a lore counter.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1],
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.PlayCard(
                You,
                new Ir.Reference("#1", "that card"),
                Duration: new Ir.While(new Ir.Did(new Ir.Remains(new Ir.Reference("#1", "that card"), "Exiled"))),
                If: new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["CountersPut"], Counters: new("lore", 1)), "ThisTurn"))));
}
