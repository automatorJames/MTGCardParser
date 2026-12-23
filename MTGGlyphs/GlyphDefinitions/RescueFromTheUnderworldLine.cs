namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rescue from the Underworld, held whole with what it means.</summary>
/// <exampledoc>Rescue from the Underworld</exampledoc>
[WholeLine]
public class RescueFromTheUnderworldLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target creature card in your graveyard. return that card and the sacrificed card to the battlefield under your control at the beginning of your next upkeep. exile ", Nib.This];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                        Binding: "#1")]),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You, true)),
                new Ir.ChangeZone(
                    new Ir.Union(
                        [
                            new Ir.Reference("#1", "that card"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Those,
                                new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.SacrificedThisWay]))]),
                    new("Battlefield"),
                    UnderControlOf: You)),
            new Ir.Exile(ThisCard)));
}
