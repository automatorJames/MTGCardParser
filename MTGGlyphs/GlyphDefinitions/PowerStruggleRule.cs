namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Power Struggle, held whole with what it means.</summary>
/// <exampledoc>Power Struggle</exampledoc>
[Fallback]
public class PowerStruggleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during each player's upkeep, that player exchanges control of random target artifact, creature or land he or she controls, for control of random target permanent of the same type that a random opponent controls"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CardType.Artifact, CardType.Creature, CardType.Land],
                            [Ir.Manner.AtRandom],
                            new(Player(Ir.PlayerKind.ThatPlayer))),
                        1,
                        Binding: "#1")]),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CardType.Permanent],
                            [Ir.Manner.AtRandom],
                            new(Player(Ir.PlayerKind.ThatPlayer), Negated: true),
                            [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#1", "it"))]),
                        1,
                        Binding: "#2")]),
            new Ir.ExchangeControl([new Ir.Reference("#1", "it"), new Ir.Reference("#2", "that permanent")])));
}
