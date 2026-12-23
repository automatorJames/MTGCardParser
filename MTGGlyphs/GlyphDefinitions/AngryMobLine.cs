namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Angry Mob, held whole with what it means.</summary>
/// <exampledoc>Angry Mob</exampledoc>
[WholeLine]
public class AngryMobLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during your turn, ", Nib.This, "'s power and toughness are each equal to 2 plus the number of swamps your opponents control. during turns other than yours, ", Nib.This, "'s power and toughness are each 2"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.SetStats(
                    ThisCard,
                    "PowerAndToughness",
                    new Ir.Arithmetic(
                        2,
                        "Plus",
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([LandType.Swamp], Controller: new(Player(Ir.PlayerKind.YourOpponents))))))),
                new Ir.ItsPhase(new("Turn", Whose: You))),
            new Ir.StaticAbility(
                new Ir.SetStats(ThisCard, "PowerAndToughness", 2),
                new Ir.Not(new Ir.ItsPhase(new("Turn", Whose: You))))]);
}
