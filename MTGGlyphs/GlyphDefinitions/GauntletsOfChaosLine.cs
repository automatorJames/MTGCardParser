namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gauntlets of Chaos, held whole with what it means.</summary>
/// <exampledoc>Gauntlets of Chaos</exampledoc>
[WholeLine]
public class GauntletsOfChaosLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{5}, sacrifice this artifact: exchange control of target artifact, creature, or land you control and target permanent an opponent controls that shares one of those types with it. if those permanents are exchanged this way, destroy all auras attached to them"];

    // Exchange an artifact, creature or land of yours with an opponent's permanent sharing one of those three types with it; if the exchange happened, destroy the auras on both. The second sentence is folded in.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{5}"]), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.ExchangeControl(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Artifact, CardType.Creature, CardType.Land], Controller: YouControl),
                        Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [CardType.Permanent],
                            Controller: new(Player(Ir.PlayerKind.AnyOpponent)),
                            With: [new Ir.SharesCharacteristic("CardType:Artifact,Creature,Land", new Ir.Reference("#1", "it"))]),
                        Binding: "#2")]),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.Destroy(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CreatureType.Aura],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.AttachedTo,
                                    new Ir.Union([new Ir.Reference("#1", "them"), new Ir.Reference("#2", "them")]))]),
                        Binding: "#3")))));
}
