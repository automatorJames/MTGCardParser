namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bold Plagiarist, held whole with what it means.</summary>
/// <exampledoc>Bold Plagiarist</exampledoc>
[Fallback]
public class BoldPlagiaristRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent puts one or more counters on a creature they control, they put the same number and kind of counters on this creature"];

    // Of each kind put.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent)))),
            ["CountersPut"],
            Actor: Player(Ir.PlayerKind.AnyOpponent)),
        new Ir.PutCounters(ThisCard, new("ThatKind", new Ir.Special("ThatMany"))));
}
