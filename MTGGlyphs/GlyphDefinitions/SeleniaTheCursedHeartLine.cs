namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Selenia, the Cursed Heart, held whole with what it means.</summary>
/// <exampledoc>Selenia, the Cursed Heart</exampledoc>
[WholeLine]
public class SeleniaTheCursedHeartLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when selenia dies, create a legendary black aura curse enchantment token named selenia's curse attached to target opponent. the token has enchant player and \"if enchanted player would lose life, they lose twice that much life instead"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Enchantment"],
                ["Aura", "Curse"],
                ["Black"],
                Name: "Selenia's Curse",
                Abilities: [
                    new Ir.EnchantAbility(Player(Ir.PlayerKind.AnyPlayer)),
                    new Ir.ReplacementAbility(
                        new Ir.Replacement(
                            new Ir.WouldHappen(
                                new Ir.PlayerSelector(Ir.PlayerKind.EnchantedPlayer, Binding: "#1"),
                                new Ir.LoseLife(
                                    new Ir.PlayerSelector(Ir.PlayerKind.EnchantedPlayer, Binding: "#1"),
                                    new Ir.Special("ThatMuch"))),
                            new Ir.Instead(
                                new Ir.LoseLife(new Ir.Reference("#1", "they"), new Ir.Product(new Ir.Special("ThatMuch"), 2)))))],
                AttachedTo: new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                Legendary: true),
            1));
}
