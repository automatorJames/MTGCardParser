namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Damping Engine, held whole with what it means.</summary>
/// <exampledoc>Damping Engine</exampledoc>
[WholeLine]
public class DampingEngineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["a player who controls more permanents than each other player can't play lands or cast artifact, creature, or enchantment spells. that player may sacrifice a permanent of their choice for that player to ignore this effect until end of turn"];

    // Whoever controls more permanents can't play lands or cast artifact, creature or enchantment spells, unless they sacrifice a permanent to ignore it this turn.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.You,
                        Where: new Ir.CompareControl(
                            Player(Ir.PlayerKind.ThatPlayer),
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent])),
                            "More",
                            Player(Ir.PlayerKind.EachOpponent))),
                    "Cast",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Spell],
                            With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Creature, CardType.Enchantment])])))),
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.You,
                        Where: new Ir.CompareControl(
                            Player(Ir.PlayerKind.ThatPlayer),
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent])),
                            "More",
                            Player(Ir.PlayerKind.EachOpponent))),
                    "Play",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land])))),
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.EachOpponent,
                        Where: new Ir.CompareControl(
                            Player(Ir.PlayerKind.ThatPlayer),
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent])),
                            "More",
                            You)),
                    "Cast",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Spell],
                            With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Creature, CardType.Enchantment])])))),
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.EachOpponent,
                        Where: new Ir.CompareControl(
                            Player(Ir.PlayerKind.ThatPlayer),
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent])),
                            "More",
                            You)),
                    "Play",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land])))),
            new Ir.ActivatedAbility(
                [
                    new Ir.ActionCost(
                        new Ir.Sacrifice(
                            You,
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], Controller: YouControl))))],
                new Ir.IgnoreThisEffect()),
            new Ir.ActivationLimits(
                [
                    new("AnyPlayer"),
                    new(
                        "If",
                        If: new Ir.And(
                            [
                                new Ir.CompareControl(
                                    You,
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent])),
                                    "More",
                                    Player(Ir.PlayerKind.EachOpponent)),
                                new Ir.Not(new Ir.IgnoresThis(You))]))])]);
}
