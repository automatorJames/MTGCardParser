namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dragon's Disciple, held whole with what it means.</summary>
/// <exampledoc>Dragon's Disciple</exampledoc>
[WholeLine]
public class DragonsDiscipleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature enters, you may reveal a dragon card from your hand. if you do or if you control a dragon, this creature enters with a +1/+1 counter on it"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ReplacementAbility(
                new Ir.AsEventHappens(
                    new Ir.ObjectEvent(ThisCard, ["Enters"]),
                    new Ir.Optional(
                        new Ir.Reveal(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Card], [CreatureType.Dragon], Zone: new("Hand", You)))),
                        You))),
            new Ir.ReplacementAbility(
                new Ir.EntersBattlefield(
                    ThisCard,
                    With: [new Ir.PutCounters(null, new("+1/+1", 1))],
                    If: new Ir.Or(
                        [
                            new Ir.OutcomeCondition(You, "Did"),
                            new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Dragon])))])))]);
}
