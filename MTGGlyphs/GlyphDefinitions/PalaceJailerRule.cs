namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Palace Jailer, held whole with what it means.</summary>
/// <exampledoc>Palace Jailer</exampledoc>
[Fallback]
public class PalaceJailerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, exile target creature an opponent controls until an opponent becomes the monarch"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#2"),
            new Ir.UntilEvent(new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "BecomesTheMonarch"))));
}
