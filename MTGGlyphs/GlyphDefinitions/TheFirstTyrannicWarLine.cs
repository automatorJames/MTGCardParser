namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The First Tyrannic War, held whole with what it means.</summary>
/// <exampledoc>The First Tyrannic War</exampledoc>
[WholeLine]
public class TheFirstTyrannicWarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — you may put a creature card from your hand onto the battlefield. if its mana cost contains {x}, it enters with a number of +1/+1 counters on it equal to the number of lands you control"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1],
        new Ir.Optional(
            Steps(
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Hand", You)),
                            1,
                            Binding: "#1")]),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "it")), new Ir.ManaCostHas("{x}")]))),
                    new Ir.ChangeZone(
                        new Ir.Reference("#1", "it"),
                        new("Battlefield"),
                        With: [
                            new Ir.PutCounters(
                                null,
                                new(
                                    "+1/+1",
                                    new Ir.CountOf(
                                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))))]),
                    new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Battlefield")))),
            You));
}
