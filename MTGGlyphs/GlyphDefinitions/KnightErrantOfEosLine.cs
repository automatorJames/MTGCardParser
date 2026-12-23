namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Knight-Errant of Eos, held whole with what it means.</summary>
/// <exampledoc>Knight-Errant of Eos</exampledoc>
[WholeLine]
public class KnightErrantOfEosLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, look at the top six cards of your library. you may reveal up to two creature cards with mana value x or less from among them, where x is the number of creatures that convoked this creature. put the revealed cards into your hand, then shuffle"];

    // Look at six; take up to two creatures with mana value up to the creatures that convoked it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    6)),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.CountOf(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new([CardType.Creature], With: [new Ir.Related(Ir.Relation.Convoked, ThisCard)]))),
                                    Ir.Comparison.LessOrEqual),
                                new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                        2,
                        true),
                    new("Hand", You)),
                You),
            new Ir.Shuffle(You)));
}
