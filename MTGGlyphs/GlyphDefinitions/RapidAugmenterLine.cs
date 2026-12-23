namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rapid Augmenter, held whole with what it means.</summary>
/// <exampledoc>Rapid Augmenter</exampledoc>
[WholeLine]
public class RapidAugmenterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another creature you control enters, if it wasn't cast, put a +1/+1 counter on this creature and this creature can't be blocked this turn"];

    // Freestrider Commando's "wasn't cast" said of the creature that entered; Aetherling's unblockable this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Other: true, Binding: "#1"),
            ["EntersTheBattlefield"]),
        Steps(
            new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
            new Ir.CombatRestriction(ThisCard, ["BeBlocked"], Duration: new Ir.ThisTurn())),
        new Ir.WasCast(new Ir.Reference("#1", "it"), null, Negated: true));
}
