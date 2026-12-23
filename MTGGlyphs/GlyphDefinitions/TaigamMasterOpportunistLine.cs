namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Taigam, Master Opportunist, held whole with what it means.</summary>
/// <exampledoc>Taigam, Master Opportunist</exampledoc>
[WholeLine]
public class TaigamMasterOpportunistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["flurry — whenever you cast your second spell each turn, copy it, then exile the spell you cast with four time counters on it. if it doesn't have suspend, it gains suspend. (at the beginning of its owner's upkeep, they remove a time counter. when the last is removed, they may play it without paying its mana cost. if it's a creature, it has haste"];

    // Copy it, then exile the spell cast (the trigger's subject) with four time counters; it gains suspend. The reminder's triggers are suspend's own (Game.SuspendTriggers).
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Flurry",
        new Ir.TriggeredAbility(
            new Ir.SpellCastEvent(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Spell], [SpellOrdinal.Second, SpellCountPeriod.EachTurn]),
                    Binding: "#1")),
            Steps(
                new Ir.CopySpell(new Ir.Reference("#1", "that spell")),
                new Ir.Exile(new Ir.Reference("#1", "that spell"), WithCounters: new("time", 4)),
                new Ir.Conditional(
                    new Ir.HasKeywordsCondition(new Ir.Reference("#1", "it"), ["Suspend"], true),
                    new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("Suspend")])))));
}
