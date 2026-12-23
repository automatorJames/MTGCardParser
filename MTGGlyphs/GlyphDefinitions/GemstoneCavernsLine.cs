namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gemstone Caverns, held whole with what it means.</summary>
/// <exampledoc>Gemstone Caverns</exampledoc>
[WholeLine]
public class GemstoneCavernsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if this card is in your opening hand and you're not the starting player, you may begin the game with ", Nib.This, " on the battlefield with a luck counter on it. if you do, exile a card from your hand"];

    // Not the starting player: may begin on the battlefield with a luck counter, exiling a card from hand.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.BeginGameOnBattlefield(
            true,
            Steps(
                new Ir.PutCounters(ThisCard, new("luck", 1)),
                new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))))));
}
