namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Preston Garvey, Minuteman, held whole with what it means.</summary>
/// <exampledoc>Preston Garvey, Minuteman</exampledoc>
[WholeLine]
public class PrestonGarveyMinutemanLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, create a green aura enchantment token named settlement attached to up to one target land you control. it has enchant land and \"enchanted land has '{t}: add one mana of any color"];

    // The aura token's enchant and granted ability in full.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Enchantment"],
                ["Aura"],
                ["Green"],
                Name: "Settlement",
                Abilities: [
                    new Ir.EnchantAbility(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land]))),
                    new Ir.StaticAbility(
                        new Ir.GrantAbility(
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Land], [AttachedBy.Enchanted])),
                            new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")]))))],
                AttachedTo: new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Land], Controller: YouControl), 1, true, Binding: "#1")),
            1));
}
