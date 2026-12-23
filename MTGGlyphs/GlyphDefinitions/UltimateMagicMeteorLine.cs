namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ultimate Magic: Meteor, held whole with what it means.</summary>
/// <exampledoc>Ultimate Magic: Meteor</exampledoc>
[WholeLine]
public class UltimateMagicMeteorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals 7 damage to each creature. if this spell was cast from exile, for each opponent, choose an artifact or land that player controls. destroy the chosen permanents"];

    // With one opponent, one permanent.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(ThisCard, [new(7, new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])))]),
            new Ir.Conditional(
                new Ir.WasCast(ThisCard, null, new("Exile")),
                Steps(
                    new Ir.ChooseEffect(
                        You,
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Permanent],
                                    Controller: new(Player(Ir.PlayerKind.AnyOpponent)),
                                    With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Land])]),
                                1,
                                Binding: "#1")]),
                    new Ir.Destroy(new Ir.Reference("#1", "the chosen permanents"))))));
}
