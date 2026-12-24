namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Honest Work, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Honest Work</exampledoc>
[Fallback]
public class HonestWorkRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature loses all abilities and is a citizen with base power and toughness 1/1 and \"{t}: add {c}\" named humble merchant"];


    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.LoseAllAbilities(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]))),
            new Ir.Animate(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                Subtypes: ["Citizen"],
                BaseStats: new(1, 1)),
            new Ir.GrantAbility(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaAmount(["{c}"])]))),
            new Ir.NameGiven(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])), Name: "Humble Merchant")));
}
