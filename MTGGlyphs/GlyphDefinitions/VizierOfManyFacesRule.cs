namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Vizier of Many Faces, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Vizier of Many Faces</exampledoc>
/// <examplecapture>you may have this creature enter as a copy of any creature on the battlefield, except if this creature was embalmed, the token has no mana cost, it's white, and it's a zombie in addition to its other types</examplecapture>
[Fallback]
public class VizierOfManyFacesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have this creature enter as a copy of any creature on the battlefield, except if this creature was embalmed, the token has no mana cost, it's white, and it's a zombie in addition to its other types"];

    // Enters as a copy (Game.CreateCopyToken now runs entry replacements and Embalm marks the token Embalmed); when embalmed, has no mana cost, is white and is a Zombie in addition.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
            new Ir.Conditional(
                new Ir.WasCastWith(ThisCard, "Embalmed"),
                new Ir.Optional(
                    new Ir.BecomeCopy(
                        ThisCard,
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Zone: new("Battlefield"))),
                        "EntersAs",
                        Exceptions: [
                            new Ir.BecomesAspect(new Ir.Reference(null, "it"), [new("NoManaCost", "CardAspect")]),
                            new Ir.BecomesAspect(new Ir.Reference(null, "it"), [ManaColor.White]),
                            new Ir.BecomesAspect(new Ir.Reference(null, "it"), [CreatureType.Zombie], true)]),
                    You),
                new Ir.Optional(
                    new Ir.BecomeCopy(
                        ThisCard,
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Zone: new("Battlefield"))),
                        "EntersAs"),
                    You))));
}
