namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Goblin Welder, held whole with what it means.</summary>
/// <exampledoc>Goblin Welder</exampledoc>
[WholeLine]
public class GoblinWelderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: choose target artifact a player controls and target artifact card in that player's graveyard. if both targets are still legal as this ability resolves, that player simultaneously sacrifices the artifact and returns the artifact card to the battlefield"];

    // Swap an artifact for one in its controller's graveyard.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.Conditional(
            new Ir.And(
                [
                    new Ir.IsInZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Artifact]), Binding: "#1"),
                        new("Battlefield")),
                    new Ir.IsInZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Artifact],
                                Zone: new(
                                    "Graveyard",
                                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "the artifact")))),
                            Binding: "#2"),
                        new("Graveyard"))]),
            Steps(
                new Ir.Sacrifice(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "the artifact")),
                    new Ir.Reference("#1", "the artifact")),
                new Ir.ChangeZone(
                    new Ir.Reference("#2", "the artifact card"),
                    new("Battlefield"),
                    UnderControlOf: Player(Ir.PlayerKind.OwnerOf)))));
}
