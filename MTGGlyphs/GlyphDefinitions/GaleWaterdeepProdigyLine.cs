namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gale, Waterdeep Prodigy, held whole with what it means.</summary>
/// <exampledoc>Gale, Waterdeep Prodigy</exampledoc>
[WholeLine]
public class GaleWaterdeepProdigyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast an instant or sorcery spell from your hand, you may cast up to one target card of the other type from your graveyard. if a spell cast from your graveyard this way would be put into your graveyard, exile it instead"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [CardType.Instant], With: [new Ir.CastFrom(new("Hand", You))]))),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Card], [CardType.Sorcery], Zone: new("Graveyard", You)),
                            1,
                            true)),
                    You)),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "ThatSpell"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(new Ir.Reference(null, "it")))),
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [CardType.Sorcery], With: [new Ir.CastFrom(new("Hand", You))]))),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Card], [CardType.Instant], Zone: new("Graveyard", You)),
                            1,
                            true)),
                    You)),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "ThatSpell"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(new Ir.Reference(null, "it"))))]);
}
