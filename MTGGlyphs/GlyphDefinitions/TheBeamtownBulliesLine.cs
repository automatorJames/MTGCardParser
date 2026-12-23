namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Beamtown Bullies, held whole with what it means.</summary>
/// <exampledoc>The Beamtown Bullies</exampledoc>
[WholeLine]
public class TheBeamtownBulliesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: target opponent whose turn it is puts target nonlegendary creature card from your graveyard onto the battlefield under their control. it gains haste. goad it. at the beginning of the next end step, exile it. (until your next turn, that creature attacks each combat if able and attacks a player other than you if able"];

    // The opponent whose turn it is: it can be activated in their turn only.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Card], [CardType.Creature, Not(Supertype.Legendary)], Zone: new("Graveyard", You)),
                            Binding: "#1"),
                        new("Battlefield"),
                        UnderControlOf: Player(Ir.PlayerKind.TargetOpponent)),
                    new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("Haste")]),
                    new Ir.KeywordAction([new("Goad")], Objects: new Ir.Reference("#1", "it")),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                        new Ir.Exile(new Ir.Reference("#1", "it"))))),
            new Ir.ActivationLimits([new("During", new("Turn", Whose: Player(Ir.PlayerKind.AnyOpponent)))])]);
}
