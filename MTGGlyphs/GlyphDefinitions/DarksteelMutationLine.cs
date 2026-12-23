namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Darksteel Mutation, held whole with what it means.</summary>
/// <exampledoc>Darksteel Mutation</exampledoc>
[WholeLine]
public class DarksteelMutationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature is an insect artifact creature with base power and toughness 0/1 and has indestructible, and it loses all other abilities, card types, and creature types"];

    // As Minimus Containment.
    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.LoseAllAbilities(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]))),
            new Ir.Animate(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                Subtypes: ["Insect"],
                Types: ["Artifact", "Creature"],
                BaseStats: new(0, 1)),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                Keywords: [new("Indestructible")])));
}
