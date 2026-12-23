namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Face of Boe, held whole with what it means.</summary>
/// <exampledoc>The Face of Boe</exampledoc>
[WholeLine]
public class TheFaceOfBoeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: you may cast a spell with suspend from your hand. if you do, pay its suspend cost rather than its mana cost. activate only as a sorcery"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Spell], [CastFrom.Hand], With: [new Ir.HasKeywords(["Suspend"])]),
                            1),
                        ByPaying: new Ir.KeywordCost(new("Suspend"))),
                    You)),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
