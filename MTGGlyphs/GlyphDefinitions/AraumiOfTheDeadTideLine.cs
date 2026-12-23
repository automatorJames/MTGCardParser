namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Araumi of the Dead Tide, held whole with what it means.</summary>
/// <exampledoc>Araumi of the Dead Tide</exampledoc>
[WholeLine]
public class AraumiOfTheDeadTideLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, exile cards from your graveyard equal to the number of opponents you have: target creature card in your graveyard gains encore until end of turn. the encore cost is equal to its mana cost. (exile the creature card and pay its mana cost: for each opponent, create a token copy that attacks that opponent this turn if able. they gain haste. sacrifice them at the beginning of the next end step. activate only as a sorcery"];

    // One opponent: one card.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [
                    new Ir.TapSelf(),
                    new Ir.ActionCost(
                        new Ir.Exile(
                            new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)), 1)))],
                new Ir.Pump(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You))),
                    Keywords: [new("Encore", Cost: new Ir.PayManaCostOf(ThisCard))],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
