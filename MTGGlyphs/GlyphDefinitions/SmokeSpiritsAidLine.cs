namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Smoke Spirits' Aid, held whole with what it means.</summary>
/// <exampledoc>Smoke Spirits' Aid</exampledoc>
[WholeLine]
public class SmokeSpiritsAidLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each of up to x target creatures, create a red aura enchantment token named smoke blessing attached to that creature. those tokens have enchant creature and \"when enchanted creature dies, it deals 1 damage to its controller and you create a treasure token"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ForEachOf(
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Enchantment"],
                    ["Aura"],
                    ["Red"],
                    Name: "Smoke Blessing",
                    Abilities: [
                        new Ir.EnchantAbility(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]))),
                        new Ir.TriggeredAbility(
                            new Ir.ObjectEvent(
                                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                                ["Dies"]),
                            Steps(
                                new Ir.DealDamage(
                                    new Ir.Reference(null, "it"),
                                    [new(1, new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")))]),
                                new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1)))],
                    AttachedTo: new Ir.Reference(null, "it")),
                1),
            new Ir.CountOf(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), new Ir.Variable("X"), true, Binding: "#1"))));
}
