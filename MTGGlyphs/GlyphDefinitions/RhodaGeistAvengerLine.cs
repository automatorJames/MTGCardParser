namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rhoda, Geist Avenger, held whole with what it means.</summary>
/// <exampledoc>Rhoda, Geist Avenger</exampledoc>
[WholeLine]
public class RhodaGeistAvengerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature an opponent controls becomes tapped, if it isn't being declared as an attacker, put a +1/+1 counter on rhoda"];

    // As Verity Circle.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#1"),
            ["BecomesTapped"]),
        new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
        new Ir.ObjectIs(new Ir.Reference("#1", "it"), [CombatState.Attacking], true, "Is"));
}
