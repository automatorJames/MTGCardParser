namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kaboom!, held whole with what it means.</summary>
/// <exampledoc>Kaboom!</exampledoc>
[WholeLine]
public class KaboomLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose any number of target players or planeswalkers. for each of them, reveal cards from the top of your library until you reveal a nonland card, ", Nib.This, " deals damage equal to that card's mana value to that player or planeswalker, then you put the revealed cards on the bottom of your library in any order"];

    // For each target in turn (ForEachOf over the targets' binding): reveal until a nonland card, damage equal to its mana value to that target, the revealed cards to the bottom.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([PlayerIdentity.Player, CardType.Planeswalker]),
                            new Ir.Special("AnyNumber"),
                            Binding: "#1")])),
            new Ir.SpellAbility(
                new Ir.ForEachOf(
                    Steps(
                        new Ir.RevealUntil(
                            You,
                            "Reveal",
                            new("Library", You),
                            new Ir.PlayerAction(
                                You,
                                "Reveal",
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)])))),
                        new Ir.DealDamage(
                            ThisCard,
                            [
                                new(
                                    new Ir.CharacteristicOf(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Those,
                                            new([Ir.ObjectKind.Card], [Not(CardType.Land)])),
                                        "ManaValue"),
                                    new Ir.Reference("#1", "that player or planeswalker"))]),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.RevealedThisWay])),
                            new("Library", You, "Bottom", "AnyOrder"))),
                    new Ir.CountOf(new Ir.Reference("#1", "them"))))]);
}
