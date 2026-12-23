namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Brothers' War, held whole with what it means.</summary>
/// <exampledoc>The Brothers' War</exampledoc>
[WholeLine]
public class TheBrothersWarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["ii — choose two target players. until your next turn, each creature they control attacks the other chosen player each combat if able"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [2],
        Steps(
            new Ir.Lasting(
                new Ir.MustCombat(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    ["Attack"],
                    "EachCombat"),
                new Ir.UntilPhase(new("Turn", Whose: You, Next: true))),
            new Ir.Lasting(
                new Ir.MustCombat(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents)))),
                    ["Attack"],
                    "EachCombat"),
                new Ir.UntilPhase(new("Turn", Whose: You, Next: true)))));
}
