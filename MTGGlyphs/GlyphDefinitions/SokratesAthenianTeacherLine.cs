namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sokrates, Athenian Teacher, held whole with what it means.</summary>
/// <exampledoc>Sokrates, Athenian Teacher</exampledoc>
[WholeLine]
public class SokratesAthenianTeacherLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sokratic dialogue — {t}: until end of turn, target creature gains \"if this creature would deal combat damage to a player, prevent that damage. this creature's controller and that player each draw half that many cards, rounded down"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "sokratic dialogue",
        new Ir.ActivatedAbility(
            [new Ir.TapSelf()],
            new Ir.Lasting(
                new Ir.GrantAbility(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature])),
                    new Ir.ReplacementAbility(
                        new Ir.Replacement(
                            new Ir.WouldHappen(
                                ThisCard,
                                new Ir.DealDamage(ThisCard, [new(null, Player(Ir.PlayerKind.AnyPlayer))], Kind: "Combat")),
                            Steps(
                                new Ir.PreventDamage(new Ir.Special("ThatMuch")),
                                new Ir.Draw(
                                    new Ir.Union([You, Player(Ir.PlayerKind.ThatPlayer)]),
                                    new Ir.Scaled(new Ir.Special("ThatMuch"), "Half", "Down")))))),
                new Ir.UntilPhase(new("EndOfTurn")))));
}
