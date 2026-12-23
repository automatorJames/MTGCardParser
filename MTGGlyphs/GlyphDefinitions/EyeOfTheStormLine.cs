namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Eye of the Storm, held whole with what it means.</summary>
/// <exampledoc>Eye of the Storm</exampledoc>
[WholeLine]
public class EyeOfTheStormLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player casts an instant or sorcery card, exile it. then that player copies each instant or sorcery card exiled with this enchantment. for each copy, the player may cast the copy without paying its mana cost"];

    // The caster copies each instant or sorcery card exiled with this and may cast any of the copies free (rule 707.12); a copy cast isn't a card, so it doesn't trigger this again (Triggers: 'casts a … card' is nontoken).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(
            new Ir.PlayCard(
                Player(Ir.PlayerKind.AnyPlayer),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])])))),
        Steps(
            new Ir.Exile(new Ir.Reference(null, "it")),
            new Ir.CopySpell(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [
                            new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                            new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                    Binding: "#2"),
                Controller: new Ir.Reference(null, "that player")),
            new Ir.PlayCard(
                new Ir.Reference(null, "that player"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])))]),
                    new Ir.Special("AnyNumber")),
                Free: true)));
}
