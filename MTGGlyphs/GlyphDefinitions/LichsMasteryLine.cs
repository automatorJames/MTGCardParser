namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lich's Mastery, held whole with what it means.</summary>
/// <exampledoc>Lich's Mastery</exampledoc>
[WholeLine]
public class LichsMasteryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you lose life, for each 1 life you lost, exile a permanent you control or a card from your hand or graveyard"];

    // One exile per life lost, each from the battlefield, hand or graveyard as chosen.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "LosesLife"),
        Steps(
            new Ir.Repeat(new Ir.Arithmetic(new Ir.Special("ThatMany"), "Minus", 1)),
            new Ir.ChoiceOf(
                [
                    new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], Controller: YouControl))),
                    new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                    new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You))))])));
}
