namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nowhere to Run, held whole with what it means.</summary>
/// <exampledoc>Nowhere to Run</exampledoc>
[WholeLine]
public class NowhereToRunLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures your opponents control can be the targets of spells and abilities as though they didn't have hexproof. ward abilities of those creatures don't trigger"];

    // Their creatures targetable despite hexproof; their ward doesn't trigger.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CanAsThough(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents)))),
                    "BeTargeted",
                    "Hexproof",
                    false,
                    By: You)),
            new Ir.StaticAbility(
                new Ir.KeywordDoesntTrigger(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents)))),
                    "Ward"))]);
}
