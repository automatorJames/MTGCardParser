namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Alpha Brawl, held whole with what it means.</summary>
/// <exampledoc>Alpha Brawl</exampledoc>
[WholeLine]
public class AlphaBrawlLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature an opponent controls deals damage equal to its power to each other creature that player controls, then each of those creatures deals damage equal to its power to that creature"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#1"),
                [
                    new(
                        new Ir.CharacteristicOf(new Ir.Reference("#1", "its", "creature"), "Power"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Each,
                            new([CardType.Creature], Controller: new(new Ir.Reference(null, "that player"))),
                            Other: true,
                            Binding: "#2"))]),
            new Ir.DealDamage(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature])),
                [
                    new(
                        new Ir.CharacteristicOf(new Ir.Reference(null, "its"), "Power"),
                        new Ir.Reference("#1", "that creature", "creature"))])));
}
