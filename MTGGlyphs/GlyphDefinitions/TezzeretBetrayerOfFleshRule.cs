namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tezzeret, Betrayer of Flesh, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tezzeret, Betrayer of Flesh</exampledoc>
[Fallback]
public class TezzeretBetrayerOfFleshRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the first activated ability of an artifact you activate each turn costs {2} less to activate"];

    // Activated abilities of artifacts that you activate cost {2} less, the first of them each turn.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Ability],
                    [Ir.AbilityCategory.Activated, SpellOrdinal.First, SpellTurnScope.EachTurn],
                    new(You, "Activate"),
                    [new Ir.Related(Ir.Relation.AbilityOf, new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact])))])),
            new(["{2}"]),
            "Less",
            "Activate"));
}
