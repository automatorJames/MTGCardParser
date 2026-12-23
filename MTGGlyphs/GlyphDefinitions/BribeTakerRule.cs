namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bribe Taker, held whole with what it means.</summary>
/// <exampledoc>Bribe Taker</exampledoc>
[Fallback]
public class BribeTakerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, for each kind of counter on permanents you control, you may put your choice of a +1/+1 counter or a counter of that kind on this creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.AddCounterOfEachKind(
            ThisCard,
            Among: new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], Controller: YouControl)),
            OrPlusOne: true));
}
