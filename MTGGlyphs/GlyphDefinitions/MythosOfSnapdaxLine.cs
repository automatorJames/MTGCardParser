namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mythos of Snapdax, held whole with what it means.</summary>
/// <exampledoc>Mythos of Snapdax</exampledoc>
[WholeLine]
public class MythosOfSnapdaxLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player chooses an artifact, a creature, an enchantment, and a planeswalker from among the nonland permanents they control, then sacrifices the rest. if {b}{r} was spent to cast this spell, you choose the permanents for each player instead"];

    // One of each kind from among each player's nonland permanents, then each sacrifices the rest; with {B} and {R} spent, you choose for each player instead (Interpreter ForEachOf over players).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.And([new Ir.ManaSpent(1, ThisCard, "Black"), new Ir.ManaSpent(1, ThisCard, "Red")]),
            Steps(
                new Ir.ForEachOf(
                    new Ir.ChooseEffect(
                        You,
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
                                                new(
                                                    [Ir.ObjectKind.Permanent],
                                                    [Not(CardType.Land)],
                                                    new(new Ir.Reference("#9", "that player", "player")))))])),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(
                                            Ir.Relation.Among,
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.All,
                                                new(
                                                    [Ir.ObjectKind.Permanent],
                                                    [Not(CardType.Land)],
                                                    new(new Ir.Reference("#9", "that player", "player")))))])),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [CardType.Enchantment],
                                    With: [
                                        new Ir.Related(
                                            Ir.Relation.Among,
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.All,
                                                new(
                                                    [Ir.ObjectKind.Permanent],
                                                    [Not(CardType.Land)],
                                                    new(new Ir.Reference("#9", "that player", "player")))))])),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [CardType.Planeswalker],
                                    With: [
                                        new Ir.Related(
                                            Ir.Relation.Among,
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.All,
                                                new(
                                                    [Ir.ObjectKind.Permanent],
                                                    [Not(CardType.Land)],
                                                    new(new Ir.Reference("#9", "that player", "player")))))]))]),
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Each, new([Ir.ObjectKind.Player]), Binding: "#9"))),
                new Ir.Sacrifice(Player(Ir.PlayerKind.EachPlayer), new Ir.ObjectSelector(Ir.Quantifier.Rest, null))),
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
                                            new(
                                                [Ir.ObjectKind.Permanent],
                                                [Not(CardType.Land)],
                                                new(new Ir.Reference(null, "they")))))])),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Creature],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.Among,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new(
                                                [Ir.ObjectKind.Permanent],
                                                [Not(CardType.Land)],
                                                new(new Ir.Reference(null, "they")))))])),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Enchantment],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.Among,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new(
                                                [Ir.ObjectKind.Permanent],
                                                [Not(CardType.Land)],
                                                new(new Ir.Reference(null, "they")))))])),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Planeswalker],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.Among,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new(
                                                [Ir.ObjectKind.Permanent],
                                                [Not(CardType.Land)],
                                                new(new Ir.Reference(null, "they")))))]))]),
                new Ir.Sacrifice(Player(Ir.PlayerKind.EachPlayer), new Ir.ObjectSelector(Ir.Quantifier.Rest, null)))));
}
