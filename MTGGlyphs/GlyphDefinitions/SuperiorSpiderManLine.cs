namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Superior Spider-Man, held whole with what it means.</summary>
/// <exampledoc>Superior Spider-Man</exampledoc>
[WholeLine]
public class SuperiorSpiderManLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["mind swap — you may have ", Nib.This, " enter as a copy of any creature card in a graveyard, except his name is ", Nib.This, " and he's a 4/4 spider human hero in addition to his other types. when you do, exile that card"];

    // Enters as a copy of a creature card in a graveyard, keeping his name, 4/4 and a Spider Human Hero in addition (all copiable values); when he does, the copied card (binding #1) is exiled.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "mind swap",
        new Ir.EffectLine(
            Steps(
                new Ir.Optional(
                    new Ir.BecomeCopy(
                        ThisCard,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([Ir.ObjectKind.Card, CardType.Creature], Zone: new("Graveyard")),
                            Binding: "#1"),
                        "EntersAs",
                        Exceptions: [
                            new Ir.KeepsName(),
                            new Ir.Animate(
                                new Ir.Reference(null, "it"),
                                4,
                                4,
                                Subtypes: ["Spider", "Human", "Hero"],
                                InAddition: true)]),
                    You),
                new Ir.WhenDone(You, new Ir.Exile(new Ir.Reference("#1", "that card", "card"))))));
}
