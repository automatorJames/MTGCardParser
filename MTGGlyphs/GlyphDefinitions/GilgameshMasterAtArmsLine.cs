namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gilgamesh, Master-at-Arms, held whole with what it means.</summary>
/// <exampledoc>Gilgamesh, Master-at-Arms</exampledoc>
[WholeLine]
public class GilgameshMasterAtArmsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever gilgamesh enters or attacks, look at the top six cards of your library. you may put any number of equipment cards from among them onto the battlefield. put the rest on the bottom of your library in a random order. when you put one or more equipment onto the battlefield this way, you may attach one of them to a samurai you control"];

    // Reflexive trigger folded into the resolution.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent([new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]), new Ir.ObjectEvent(ThisCard, ["Attacks"])]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    6,
                    Binding: "#1")),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CreatureType.Equipment],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                        new Ir.Special("AnyNumber"),
                        Binding: "#2"),
                    new("Battlefield")),
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "RandomOrder")),
            new Ir.Conditional(
                new Ir.ThereAre(new Ir.Reference("#2", "equipment put onto the battlefield this way")),
                new Ir.Optional(
                    new Ir.Attach(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [CreatureType.Equipment],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "them"))]),
                            1),
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Samurai], Controller: YouControl))),
                    You))));
}
