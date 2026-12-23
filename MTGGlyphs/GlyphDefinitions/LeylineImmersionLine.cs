namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Leyline Immersion, held whole with what it means.</summary>
/// <exampledoc>Leyline Immersion</exampledoc>
[WholeLine]
public class LeylineImmersionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature has ward {2} and \"{t}: add five mana in any combination of colors. spend this mana only to cast spells"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
                Keywords: [new("Ward", Cost: new Ir.PayMana(["{2}"]))]),
            new Ir.GrantAbility(
                new Ir.Reference("#1", "enchanted creature"),
                new Ir.ActivatedAbility(
                    [new Ir.TapSelf()],
                    Steps(
                        new Ir.AddMana([new Ir.ManaChoice(5, "AnyCombination")]),
                        new Ir.ManaRestriction(
                            "OnlyFor",
                            [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))]))))));
}
