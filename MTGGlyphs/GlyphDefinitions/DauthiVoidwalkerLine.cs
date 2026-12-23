namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dauthi Voidwalker, held whole with what it means.</summary>
/// <exampledoc>Dauthi Voidwalker</exampledoc>
[WholeLine]
public class DauthiVoidwalkerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, sacrifice this creature: choose an exiled card an opponent owns with a void counter on it. you may play it this turn without paying its mana cost"];

    // Chosen as it resolves, played this turn for nothing.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.WithCounters(new("void", 1))],
                            Zone: new("Exile", Player(Ir.PlayerKind.AnyOpponent))),
                        1,
                        Binding: "#1")]),
            new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#1", "it"), Free: true, Duration: new Ir.ThisTurn()), You)));
}
