namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Pyxis of Pandemonium, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Pyxis of Pandemonium</exampledoc>
/// <examplecapture>each player turns face up all cards they own exiled with this artifact, then puts all permanent cards among them onto the battlefield</examplecapture>
[Dependent]
public class PyxisOfPandemoniumEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player turns face up all cards they own exiled with this artifact, then puts all permanent cards among them onto the battlefield"];

    // Its exiled permanent cards onto the battlefield, each for its owner.
    public Ir.IrNode Means => new Ir.ChangeZone(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [
                    CardType.Artifact,
                    CardType.Battle,
                    CardType.Creature,
                    CardType.Enchantment,
                    CardType.Land,
                    CardType.Planeswalker],
                With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                Zone: new("Exile"))),
        new("Battlefield"),
        UnderControlOf: Player(Ir.PlayerKind.OwnerOf));
}
