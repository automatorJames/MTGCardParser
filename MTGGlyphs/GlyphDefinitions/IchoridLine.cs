namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ichorid, held whole with what it means.</summary>
/// <exampledoc>Ichorid</exampledoc>
[WholeLine]
public class IchoridLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if this card is in your graveyard, you may exile a black creature card other than this card from your graveyard. if you do, return this card to the battlefield"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Optional(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [ManaColor.Black, CardType.Creature], Zone: new("Graveyard", You)),
                        1,
                        Other: true)),
                You),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.ChangeZone(ThisCard, new("Battlefield")))),
        new Ir.IsInZone(ThisCard, new("Graveyard", You)));
}
