namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kazuul, Tyrant of the Cliffs, held whole with what it means.</summary>
/// <exampledoc>Kazuul, Tyrant of the Cliffs</exampledoc>
[WholeLine]
public class KazuulTyrantOfTheCliffsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature an opponent controls attacks, if you're the defending player, create a 3/3 red ogre creature token unless that creature's controller pays {3}"];

    // 'if you're the defending player' written as attacking you or your planeswalkers.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#1"),
            ["AttacksYouOrAPlaneswalkerYouControl"]),
        new Ir.UnlessPaid(
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Ogre"], ["Red"], 3, 3), 1),
            new(
                new Ir.PayMana(["{3}"]),
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature's")))));
}
