namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Deathmist Raptor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Deathmist Raptor</exampledoc>
/// <examplecapture>you may return this card from your graveyard to the battlefield face up or face down</examplecapture>
[Dependent]
public class DeathmistRaptorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may return this card from your graveyard to the battlefield face up or face down"];

    public Ir.IrNode Means => new Ir.Optional(
        new Ir.ChoiceOf([
            new Ir.ChangeZone(ThisCardInYourGraveyard, new("Battlefield")),
            new Ir.ChangeZone(ThisCardInYourGraveyard, new("Battlefield"), States: ["FaceDown"])]),
        You);

    static Ir.ObjectSelector ThisCardInYourGraveyard => new(
        Ir.Quantifier.Any,
        new(With: [new Ir.Related(Ir.Relation.Is, ThisCard)], Zone: new("Graveyard", You)),
        1);
}
