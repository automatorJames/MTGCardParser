namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Backdraft, held whole with what it means.</summary>
/// <exampledoc>Backdraft</exampledoc>
[WholeLine]
public class BackdraftLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a player who cast one or more sorcery spells this turn. ", Nib.This, " deals damage to that player equal to half the damage dealt by one of those sorcery spells this turn, rounded down"];

    // Choose among the players who cast a sorcery this turn; half (rounded down) of what one of their sorceries dealt this turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                ["Player"],
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new(
                            [Ir.ObjectKind.Player],
                            With: [
                                new Ir.Satisfying(
                                    new Ir.Happened(
                                        new Ir.PlayerAction(
                                            new Ir.Reference(null, "who"),
                                            "Cast",
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.Any,
                                                new([Ir.ObjectKind.Spell], [CardType.Sorcery]))),
                                        "ThisTurn"))]))]),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.Arithmetic(
                            new Ir.DamageDealtByOneSpell(
                                Player(Ir.PlayerKind.ThatPlayer),
                                new([Ir.ObjectKind.Spell], [CardType.Sorcery])),
                            "DividedBy",
                            2),
                        Player(Ir.PlayerKind.ThatPlayer))])));
}
