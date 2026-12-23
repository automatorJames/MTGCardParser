namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lae'zel's Acrobatics, held whole with what it means.</summary>
/// <exampledoc>Lae'zel's Acrobatics</exampledoc>
[WholeLine]
public class LaezelsAcrobaticsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["10—20 | return those cards to the battlefield under their owner's control, then exile them again. return those cards to the battlefield under their owner's control at the beginning of the next end step"];

    public Ir.IrNode Means => new Ir.DieResultRow(
        10,
        20,
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                new("Battlefield"),
                UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their"))),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their"))))));
}
