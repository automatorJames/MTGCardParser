namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Scroll Rack, held whole with what it means.</summary>
/// <exampledoc>Scroll Rack</exampledoc>
[WholeLine]
public class ScrollRackLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}, {t}: exile any number of cards from your hand face down. put that many cards from the top of your library into your hand. then look at the exiled cards and put them on top of your library in any order"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}"]), new Ir.TapSelf()],
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", You)),
                    new Ir.Special("AnyNumber"),
                    Binding: "#1"),
                Manner: "FaceDown"),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    new Ir.Special("ThatMany")),
                new("Hand", You)),
            new Ir.ChangeZone(new Ir.Reference("#1", "the exiled cards"), new("Library", You, "Top", "AnyOrder"))));
}
