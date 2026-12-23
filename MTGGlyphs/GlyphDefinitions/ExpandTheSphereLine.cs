namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Expand the Sphere, held whole with what it means.</summary>
/// <exampledoc>Expand the Sphere</exampledoc>
[WholeLine]
public class ExpandTheSphereLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top six cards of your library. put up to two land cards from among them onto the battlefield tapped and the rest on the bottom of your library in a random order. if you put fewer than two lands onto the battlefield this way, proliferate a number of times equal to the difference. (choose any number of permanents and/or players, then give each another counter of each kind already there"];

    // Proliferate (2 - lands put onto the battlefield this way) times; done before the rest go to the bottom.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.LookAt(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        6))),
            new Ir.SpellAbility(
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Land],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                            2,
                            true),
                        new("Battlefield"),
                        true),
                    new Ir.ForEachOf(
                        new Ir.KeywordAction([new("Proliferate")]),
                        new Ir.Arithmetic(
                            2,
                            "Minus",
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [CardType.Land],
                                        With: [
                                            new Ir.Satisfying(
                                                new Ir.Happened(new Ir.ObjectEvent(null, ["EntersTheBattlefield"]), "ThisWay"))]))))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Library", You, "Bottom", "RandomOrder"))))]);
}
