namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Captain Marvel, Apex Avenger, held whole with what it means.</summary>
/// <exampledoc>Captain Marvel, Apex Avenger</exampledoc>
[Fallback]
public class CaptainMarvelApexAvengerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you put one or more counters on another creature, if it's not a kree, you may put the same number and kind of counters on captain marvel"];

    // Of each kind put.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [Not(CreatureType.Kree)]), Other: true),
            ["CountersPut"],
            Actor: You),
        new Ir.Optional(new Ir.PutCounters(ThisCard, new("ThatKind", new Ir.Special("ThatMany"))), You));
}
