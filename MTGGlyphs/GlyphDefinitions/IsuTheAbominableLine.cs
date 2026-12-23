namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Isu the Abominable, held whole with what it means.</summary>
/// <exampledoc>Isu the Abominable</exampledoc>
[WholeLine]
public class IsuTheAbominableLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another snow permanent you control enters, you may pay {g}, {w}, or {u}. if you do, put a +1/+1 counter on isu"];

    // One mana of any of the three listed colors, using the engine hybrid payment options.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Permanent], [Supertype.Snow], YouControl),
                Other: true,
                Binding: "#1"),
            ["EntersTheBattlefield"]),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{g/w/u}"]), You), You),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.PutCounters(ThisCard, new("+1/+1", 1)))));
}
