namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Suspend, held whole with what it means.</summary>
/// <exampledoc>Suspend</exampledoc>
[WholeLine]
public class SuspendLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target creature and put two time counters on it. if it doesn't have ", Nib.This, ", it gains ", Nib.This, ". (at the beginning of its owner's upkeep, they remove a time counter. when the last is removed, they may play it without paying its mana cost. if it's a creature, it has haste"];

    // The card's own name is the keyword.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
            new Ir.PutCounters(new Ir.Reference("#1", "it"), new("time", 2)),
            new Ir.Conditional(
                new Ir.HasKeywordsCondition(new Ir.Reference("#1", "it"), ["Suspend"], true),
                new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("Suspend")]))));
}
