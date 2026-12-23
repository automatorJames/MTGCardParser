namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Turf War, held whole with what it means.</summary>
/// <exampledoc>Turf War</exampledoc>
[Fallback]
public class TurfWarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature deals combat damage to a player, if that player controls one or more lands with contested counters on them, that creature's controller gains control of one of those lands of their choice and untaps it"];

    // The creature's controller picks the land.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
            ["DealsCombatDamageToAPlayer"]),
        new Ir.PlayerDoes(
            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
            Steps(
                new Ir.ChooseEffect(
                    Player(Ir.PlayerKind.ThatPlayer),
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [CardType.Land],
                                Controller: new(Player(Ir.PlayerKind.ThatPlayer), Negated: true),
                                With: [new Ir.WithCounters(new("contested", 1))]),
                            1,
                            Binding: "#2")]),
                new Ir.GainControl(Player(Ir.PlayerKind.ThatPlayer), new Ir.Reference("#2", "it")),
                new Ir.Untap(new Ir.Reference("#2", "it")))));
}
