namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Glen Elendra's Answer, held whole with what it means.</summary>
/// <exampledoc>Glen Elendra's Answer</exampledoc>
[WholeLine]
public class GlenElendrasAnswerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter all spells your opponents control and all abilities your opponents control. create a 1/1 blue and black faerie creature token with flying for each spell and ability countered this way"];

    // GlenElendrasAnswerRule2.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CounterSpell(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Spell], Controller: new(Player(Ir.PlayerKind.YourOpponents)))),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([StackAbilityKind.ActivatedOrTriggeredAbility], Controller: new(Player(Ir.PlayerKind.YourOpponents))))])),
            new Ir.CreateTokens(
                new Ir.TokenSpec(["Creature"], ["Faerie"], ["Blue", "Black"], 1, 1, Keywords: [new("Flying")]),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Those,
                        new(
                            [Ir.ObjectKind.Spell, Ir.ObjectKind.Ability],
                            [new("CounteredThisWay", Vocabulary: "AffectedThisWay")]))))));
}
