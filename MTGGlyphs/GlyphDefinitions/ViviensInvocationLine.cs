namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vivien's Invocation, held whole with what it means.</summary>
/// <exampledoc>Vivien's Invocation</exampledoc>
[WholeLine]
public class ViviensInvocationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top seven cards of your library. you may put a creature card from among them onto the battlefield. put the rest on the bottom of your library in a random order. when a creature is put onto the battlefield this way, it deals damage equal to its power to target creature an opponent controls"];

    // The reflexive trigger as WhenDone.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    7)),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                        1,
                        Binding: "#1"),
                    new("Battlefield")),
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "RandomOrder")),
            new Ir.WhenDone(
                You,
                new Ir.DealDamage(
                    new Ir.Reference("#1", "it", "creature"),
                    [
                        new(
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "its", "creature"), "Power"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                                Binding: "#2"))]))));
}
