namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tamiyo, Upriser Crowned, held whole with what it means.</summary>
/// <exampledoc>Tamiyo, Upriser Crowned</exampledoc>
[WholeLine]
public class TamiyoUpriserCrownedLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures deal combat damage to you while you're the monarch, tap those creatures and put a stun counter on each of them"];

    // "those creatures" are the creatures that dealt the combat damage.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), new Ir.Special("OneOrMore"), Binding: "#1"),
            ["DealsCombatDamageToYou"],
            While: new Ir.HasDesignation(You, "Monarch")),
        Steps(
            new Ir.Tap(new Ir.Reference("#1", "those creatures", "creatures")),
            new Ir.PutCounters(new Ir.Reference("#1", "them", "creatures"), new("stun", 1))));
}
