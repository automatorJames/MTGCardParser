namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cleansing Meditation, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Cleansing Meditation</exampledoc>
/// <examplecapture>threshold — if there are seven or more cards in your graveyard, instead destroy all enchantments, then return all cards in your graveyard destroyed this way to the battlefield</examplecapture>
[Fallback]
public class CleansingMeditationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["threshold — if there are seven or more cards in your graveyard, instead destroy all enchantments, then return all cards in your graveyard destroyed this way to the battlefield"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.CountCondition(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You))),
                Ir.Comparison.GreaterOrEqual,
                7),
            Steps(
                new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Enchantment]), Binding: "#1")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.DestroyedThisWay], Zone: new("Graveyard", You))),
                    new("Battlefield"))),
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Enchantment])))));
}
