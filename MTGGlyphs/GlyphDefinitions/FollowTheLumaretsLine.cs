namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Follow the Lumarets, held whole with what it means.</summary>
/// <exampledoc>Follow the Lumarets</exampledoc>
[WholeLine]
public class FollowTheLumaretsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["infusion — look at the top four cards of your library. you may reveal a creature or land card from among them and put it into your hand. if you gained life this turn, you may instead reveal two creature and/or land cards from among them and put them into your hand. put the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Infusion",
        new Ir.SpellAbility(
            Steps(
                new Ir.LookAt(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        4,
                        Binding: "#1")),
                new Ir.Conditional(
                    new Ir.Happened(new Ir.NamedEvent("YouGainedLife"), "ThisTurn"),
                    new Ir.Optional(
                        Steps(
                            new Ir.Reveal(
                                You,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Count,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [
                                            new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them")),
                                            new Ir.QualifierChoice([CardType.Creature, CardType.Land])]),
                                    2,
                                    Binding: "#2")),
                            new Ir.ChangeZone(new Ir.Reference("#2", "those cards"), new("Hand", You))),
                        You),
                    new Ir.Optional(
                        Steps(
                            new Ir.Reveal(
                                You,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Count,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [
                                            new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them")),
                                            new Ir.QualifierChoice([CardType.Creature, CardType.Land])]),
                                    1,
                                    Binding: "#2")),
                            new Ir.ChangeZone(new Ir.Reference("#2", "those cards"), new("Hand", You))),
                        You)),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                    new("Library", You, "Bottom", "RandomOrder")))));
}
