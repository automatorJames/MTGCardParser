namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Spellweaver Volute, held whole with what it means.</summary>
/// <exampledoc>Spellweaver Volute</exampledoc>
[WholeLine]
public class SpellweaverVoluteLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a sorcery spell, copy the enchanted instant card. you may cast the copy without paying its mana cost. if you do, exile the enchanted card and attach this aura to another instant card in a graveyard"];

    // Copy the enchanted card; cast free; if so, exile it and move the aura to another instant card in a graveyard.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardType.Sorcery]))),
        Steps(
            new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([Ir.ObjectKind.Card]))),
            new Ir.Optional(
                new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Free: true),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([Ir.ObjectKind.Card]))),
                    new Ir.Attach(
                        ThisCard,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Instant, Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer)))))))));
}
