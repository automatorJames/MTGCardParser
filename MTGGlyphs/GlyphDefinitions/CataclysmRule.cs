namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cataclysm, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Cataclysm</exampledoc>
[Fallback]
public class CataclysmRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player chooses from among the permanents they control an artifact, a creature, an enchantment, and a land, then sacrifices the rest"];

    // Each player in turn chooses an artifact, a creature, an enchantment and a land from among their permanents, each a different permanent; the rest of their permanents are sacrificed.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachPlayer),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Artifact],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Permanent], Controller: new(new Ir.Reference(null, "they")))))])),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Permanent], Controller: new(new Ir.Reference(null, "they")))))])),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Enchantment],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Permanent], Controller: new(new Ir.Reference(null, "they")))))])),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Land],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Permanent], Controller: new(new Ir.Reference(null, "they")))))]))]),
            new Ir.Sacrifice(Player(Ir.PlayerKind.EachPlayer), new Ir.ObjectSelector(Ir.Quantifier.Rest, null))));
}
