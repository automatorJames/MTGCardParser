namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Rani, held whole with what it means.</summary>
/// <exampledoc>The Rani</exampledoc>
[WholeLine]
public class TheRaniLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " enters or attacks, create a red aura enchantment token named mark of ", Nib.This, " attached to another target creature. that token has enchant creature and \"enchanted creature gets +2/+2 and is goaded"];

    // As Shiny Impetus goads.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent([new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]), new Ir.ObjectEvent(ThisCard, ["Attacks"])]),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Enchantment"],
                ["Aura"],
                ["Red"],
                Name: "Mark of the Rani",
                Abilities: [
                    new Ir.EnchantAbility(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]))),
                    new Ir.StaticAbility(
                        new Ir.Pump(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Attached,
                                new([CardType.Creature], [AttachedBy.Enchanted]),
                                Binding: "#1"),
                            2,
                            2)),
                    new Ir.StaticAbility(
                        new Ir.MustCombat(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Attached,
                                new([CardType.Creature], [AttachedBy.Enchanted]),
                                Binding: "#1"),
                            ["Attack"],
                            Goaded: true))],
                AttachedTo: new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Other: true, Binding: "#2")),
            1));
}
