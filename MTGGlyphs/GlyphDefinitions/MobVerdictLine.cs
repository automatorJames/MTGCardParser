namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mob Verdict, held whole with what it means.</summary>
/// <exampledoc>Mob Verdict</exampledoc>
[WholeLine]
public class MobVerdictLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["secret council — each player secretly votes for another player, then those votes are revealed. for each vote an opponent received, ", Nib.This, " deals 2 damage to that player and each creature that player controls. for each vote you received, draw a card"];

    // Of two players each can only vote for the other: one vote each.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "SecretCouncil",
        new Ir.SpellAbility(
            Steps(
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            2,
                            new Ir.Union(
                                [
                                    Player(Ir.PlayerKind.EachOpponent),
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))))]))]),
                new Ir.Draw(You, 1))));
}
