namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mangara's Blessing, held whole with what it means.</summary>
/// <exampledoc>Mangara's Blessing</exampledoc>
[WholeLine]
public class MangarasBlessingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when a spell or ability an opponent controls causes you to discard this card, you gain 2 life, and you return this card from your graveyard to your hand at the beginning of the next end step"];

    // Sand Golem's discard trigger: gain 2 life, and a delayed trigger returns the card from the graveyard to the hand at the next end step.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Discarded"], By: "SpellOrAbility", ByController: new(Player(Ir.PlayerKind.AnyOpponent))),
        Steps(
            new Ir.GainLife(You, 2),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(With: [new Ir.Related(Ir.Relation.Is, ThisCard)], Zone: new("Graveyard", You)),
                        1),
                    new("Hand", You)))));
}
