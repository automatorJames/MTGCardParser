namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Revival Experiment, held whole with what it means.</summary>
/// <exampledoc>Revival Experiment</exampledoc>
[WholeLine]
public class RevivalExperimentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each permanent type, return up to one card of that type from your graveyard to the battlefield. you lose 3 life for each card returned this way. exile ", Nib.This];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Artifact], Zone: new("Graveyard", You)),
                            1,
                            true),
                        new("Battlefield")),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.LoseLife(You, 3)),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Battle], Zone: new("Graveyard", You)),
                            1,
                            true),
                        new("Battlefield")),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.LoseLife(You, 3)),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                            1,
                            true),
                        new("Battlefield")),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.LoseLife(You, 3)),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Enchantment], Zone: new("Graveyard", You)),
                            1,
                            true),
                        new("Battlefield")),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.LoseLife(You, 3)),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Land], Zone: new("Graveyard", You)),
                            1,
                            true),
                        new("Battlefield")),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.LoseLife(You, 3)),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Planeswalker], Zone: new("Graveyard", You)),
                            1,
                            true),
                        new("Battlefield")),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.LoseLife(You, 3)))),
            new Ir.SpellAbility(new Ir.Exile(ThisCard))]);
}
