namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Global Ruin, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Global Ruin</exampledoc>
[Fallback]
public class GlobalRuinRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player chooses from the lands they control a land of each basic land type, then sacrifices the rest"];

    // Each player in turn chooses a land of each basic land type from among their lands, each a different land; the rest of their lands are sacrificed.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachPlayer),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Land],
                            [LandType.Plains],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Land], Controller: new(new Ir.Reference(null, "they")))))])),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Land],
                            [LandType.Island],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Land], Controller: new(new Ir.Reference(null, "they")))))])),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Land],
                            [LandType.Swamp],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Land], Controller: new(new Ir.Reference(null, "they")))))])),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Land],
                            [LandType.Mountain],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Land], Controller: new(new Ir.Reference(null, "they")))))])),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Land],
                            [LandType.Forest],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Land], Controller: new(new Ir.Reference(null, "they")))))]))]),
            new Ir.Sacrifice(Player(Ir.PlayerKind.EachPlayer), new Ir.ObjectSelector(Ir.Quantifier.Rest, null))));
}
