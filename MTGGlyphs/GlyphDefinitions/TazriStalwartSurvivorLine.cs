namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tazri, Stalwart Survivor, held whole with what it means.</summary>
/// <exampledoc>Tazri, Stalwart Survivor</exampledoc>
[WholeLine]
public class TazriStalwartSurvivorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature you control has \"{t}: add one mana of any of this creature's colors. spend this mana only to activate an ability of a creature. activate only if this creature has another activated ability"];

    // Your creatures with another activated ability tap for their colors, spent only on creatures' abilities.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.AddMana([new Ir.ManaChoice(1, "ItsColors")]),
                    new Ir.ManaRestriction(
                        "OnlyFor",
                        [
                            new(
                                "Activate",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [Ir.ObjectKind.Ability],
                                        [AbilitiesWord.AnAbility],
                                        With: [
                                            new Ir.Related(
                                                Ir.Relation.AbilityOf,
                                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"))])))]))),
            Limits: new(
                [
                    new(
                        "If",
                        If: new Ir.IsKind(
                            ThisCard,
                            [CardType.Creature],
                            Qualified: new(Qualifiers: [new("AnotherActivatedAbility", Vocabulary: "AbilityPresence")])))])));
}
