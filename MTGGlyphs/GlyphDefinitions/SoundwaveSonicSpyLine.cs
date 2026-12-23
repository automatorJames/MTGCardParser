namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Soundwave, Sonic Spy, held whole with what it means.</summary>
/// <exampledoc>Soundwave, Sonic Spy // Soundwave, Superior Captain</exampledoc>
[WholeLine]
public class SoundwaveSonicSpyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creature tokens you control deal combat damage to a player, exile target instant or sorcery card with mana value equal to the damage dealt from their graveyard. copy it. you may cast the copy without paying its mana cost. if you do, convert soundwave"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([TokenWord.Token], [CardType.Creature], YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#2"),
            ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [
                            new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                            new Ir.CharacteristicBound(["ManaValue"], new Ir.Special("ThatMuch"), Ir.Comparison.Equal)],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))),
                    Binding: "#1")),
            new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.It]))),
            new Ir.Optional(
                new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Free: true),
                You),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.Transform(ThisCard))));
}
