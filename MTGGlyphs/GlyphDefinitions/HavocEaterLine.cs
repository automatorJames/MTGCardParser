namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Havoc Eater, held whole with what it means.</summary>
/// <exampledoc>Havoc Eater</exampledoc>
[WholeLine]
public class HavocEaterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, for each opponent, goad up to one target creature that opponent controls. put x +1/+1 counters on this creature, where x is the total power of creatures goaded this way"];

    // When this creature enters, goad up to one target creature an opponent controls. put x +1/+1 counters on this creature, where x is that creature's power.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.KeywordAction(
                [new("Goad")],
                Objects: new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                    UpTo: true,
                    Binding: "#2")),
            new Ir.LetVariable(
                new Ir.PutCounters(ThisCard, new("+1/+1", new Ir.Variable("X"))),
                "X",
                new Ir.CharacteristicOf(new Ir.Reference("#2", "that creature", "creature"), "Power"))));
}
