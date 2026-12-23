namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Lord of Pain, held whole with what it means.</summary>
/// <exampledoc>The Lord of Pain</exampledoc>
[WholeLine]
public class TheLordOfPainLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player casts their first spell each turn, choose another target player. ", Nib.This, " deals damage equal to that spell's mana value to the chosen player"];

    // With two players the other target is whoever isn't casting.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [SpellOrdinal.First, SpellCountPeriod.EachTurn]))),
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            new Ir.CharacteristicOf(new Ir.Reference(null, "ThatSpell"), "ManaValue"),
                            Player(Ir.PlayerKind.AnyOpponent))])),
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    Player(Ir.PlayerKind.AnyOpponent),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [SpellOrdinal.First, SpellCountPeriod.EachTurn]))),
                new Ir.DealDamage(ThisCard, [new(new Ir.CharacteristicOf(new Ir.Reference(null, "ThatSpell"), "ManaValue"), You)]))]);
}
