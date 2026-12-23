namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nick Fury, Agent of S.H.I.E.L.D., held whole with what it means.</summary>
/// <exampledoc>Nick Fury, Agent of S.H.I.E.L.D.</exampledoc>
[WholeLine]
public class NickFuryAgentOfSHIELDLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["power-up — {w}{u}{b}{r}{g}: put two +1/+1 counters on nick fury, then look at the top seven cards of your library. you may put a hero, equipment, or vehicle card from among them onto the battlefield. if it's a double-faced card, you may transform it. put the rest on the bottom of your library in a random order. (activate each power-up ability only once. reduce the cost by his mana cost if he entered this turn"];

    // Put a hero, equipment, or vehicle from the top seven onto the battlefield, transformed if you like.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "PowerUp",
        new Ir.ActivatedAbility(
            [new Ir.PayMana(["{w}", "{u}", "{b}", "{r}", "{g}"])],
            Steps(
                new Ir.PutCounters(ThisCard, new("+1/+1", 2)),
                new Ir.LookAt(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        7)),
                new Ir.Optional(
                    Steps(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [
                                        new Ir.QualifierChoice([CreatureType.Hero, CreatureType.Equipment, CreatureType.Vehicle]),
                                        new Ir.Related(
                                            Ir.Relation.Among,
                                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])))]),
                                1,
                                Binding: "#2"),
                            new("Battlefield")),
                        new Ir.Optional(new Ir.Transform(new Ir.Reference("#2", "it")), You)),
                    You),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                    new("Library", You, "Bottom", "RandomOrder")))));
}
