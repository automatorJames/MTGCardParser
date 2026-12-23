namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of United Battlefront, held whole with what it means.</summary>
/// <exampledoc>United Battlefront</exampledoc>
[WholeLine]
public class UnitedBattlefrontLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top seven cards of your library. put up to two noncreature, nonland permanent cards with mana value 3 or less from among them onto the battlefield. put the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    7)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(CardType.Creature), Not(CardType.Land), CardType.Permanent],
                        With: [
                            new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.LessOrEqual),
                            new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                    2,
                    true),
                new("Battlefield")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
