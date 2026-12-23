namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hans Eriksson, held whole with what it means.</summary>
/// <exampledoc>Hans Eriksson</exampledoc>
[WholeLine]
public class HansErikssonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " attacks, reveal the top card of your library. if it's a creature card, put it onto the battlefield tapped and attacking defending player or a planeswalker they control. otherwise, put that card into your hand. when you put a creature card onto the battlefield this way, it fights ", Nib.This];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "it"), [CardType.Creature]),
                Steps(
                    new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Battlefield"), true, States: ["Attacking"]),
                    new Ir.WhenDone(You, new Ir.Fight(new Ir.Reference("#1", "it"), ThisCard))),
                new Ir.ChangeZone(new Ir.Reference("#1", "that card"), new("Hand", You)))));
}
