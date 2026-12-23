namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Meeting of the Five, held whole with what it means.</summary>
/// <exampledoc>Meeting of the Five</exampledoc>
[WholeLine]
public class MeetingOfTheFiveLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top ten cards of your library. you may cast spells with exactly three colors from among them this turn. add {w}{w}{u}{u}{b}{b}{r}{r}{g}{g}. spend this mana only to cast spells with exactly three colors"];

    // Exile ten; cast three-color spells among them this turn; ten mana for three-color spells.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                Steps(
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                            10)),
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [new("ExactlyThree", Vocabulary: "ColorCount")],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))])),
                            Duration: new Ir.ThisTurn()),
                        You))),
            new Ir.SpellAbility(
                new Ir.AddMana([new Ir.ManaAmount(["{w}", "{w}", "{u}", "{u}", "{b}", "{b}", "{r}", "{r}", "{g}", "{g}"])])),
            new Ir.SpellAbility(
                new Ir.ManaRestriction(
                    "OnlyFor",
                    [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Spell], [new("ExactlyThree", Vocabulary: "ColorCount")])))]))]);
}
