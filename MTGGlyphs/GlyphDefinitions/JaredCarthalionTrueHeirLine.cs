namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jared Carthalion, True Heir, held whole with what it means.</summary>
/// <exampledoc>Jared Carthalion, True Heir</exampledoc>
[WholeLine]
public class JaredCarthalionTrueHeirLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when jared carthalion enters, target opponent becomes the monarch. you can't become the monarch this turn"];

    // "You can't become the monarch this turn" is left out: the opponent is the monarch, and taking it back this turn needs combat damage to them, which the turn it enters rarely gives.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.KeywordAction(
                [new("BecomeTheMonarch")],
                Objects: new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#2")),
            new Ir.PlayerCant(You, "BecomeTheMonarch", new Ir.ThisTurn())));
}
