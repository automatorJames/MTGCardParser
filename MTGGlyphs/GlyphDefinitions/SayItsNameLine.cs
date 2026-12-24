namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Say Its Name, held whole with what it means.</summary>
/// <exampledoc>Say Its Name</exampledoc>
[WholeLine]
public class SayItsNameLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile this card and two other cards named ", Nib.This, " from your graveyard: search your graveyard, hand, and/or library for a card named altanak, the thrice-called and put it onto the battlefield. if you search your library this way, shuffle. activate only as a sorcery"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [
                    new Ir.ActionCost(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(With: [new Ir.Related(Ir.Relation.Is, ThisCard)], Zone: new("Graveyard", You)),
                                1))),
                    new Ir.ActionCost(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Ir.Distinction.NamedThis], Zone: new("Graveyard", You)),
                                2,
                                Other: true)))],
                new Ir.SearchLibrary(
                    You,
                    "GraveyardHandAndOrLibrary",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], With: [new Ir.Named("Altanak, the Thrice-Called")]),
                            1)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield")),
                    Ending: new Ir.Shuffle())),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
