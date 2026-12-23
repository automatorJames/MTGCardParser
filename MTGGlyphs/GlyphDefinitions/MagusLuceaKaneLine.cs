namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Magus Lucea Kane, held whole with what it means.</summary>
/// <exampledoc>Magus Lucea Kane</exampledoc>
[WholeLine]
public class MagusLuceaKaneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["psychic stimulus — {t}: add {c}{c}. when you next cast a spell with {x} in its mana cost or activate an ability with {x} in its activation cost this turn, copy that spell or ability. you may choose new targets for the copy. (a copy of a permanent spell becomes a token"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "Psychic Stimulus",
        new Ir.ActivatedAbility(
            [new Ir.TapSelf()],
            Steps(
                new Ir.AddMana([new Ir.ManaAmount(["{c}", "{c}"])]),
                new Ir.Delayed(
                    new Ir.EitherEvent(
                        [
                            new Ir.SpellCastEvent(
                                You,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([Ir.ObjectKind.Spell], With: [new Ir.ManaCostHas("{x}")])),
                                NextThisTurn: true),
                            new Ir.PlayerAction(
                                You,
                                "Activate",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [Ir.ObjectKind.Ability],
                                        [Not(AbilityKindWord.Mana), new("XCost", Vocabulary: "AbilityKindWord")])))]),
                    Steps(
                        new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([new("SpellOrAbility", "CopiedSpell")]))),
                        new Ir.Optional(
                            new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                            You))))));
}
