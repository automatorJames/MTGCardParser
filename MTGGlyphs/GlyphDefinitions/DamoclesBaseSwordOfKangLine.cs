namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Damocles Base, Sword of Kang, held whole with what it means.</summary>
/// <exampledoc>Damocles Base, Sword of Kang</exampledoc>
[WholeLine]
public class DamoclesBaseSwordOfKangLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever damocles base deals combat damage to a player, that player faces a villainous choice — they sacrifice a nontoken creature of their choice, or they lose 2 life and you draw two cards"];

    // Handwritten: the grammar's villainous choice with "you draw two cards" moved into the second option, where the card puts it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        new Ir.ChoiceOf(
            [
                new Ir.Sacrifice(
                    Player(Ir.PlayerKind.ThatPlayer),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            [Not(TokenWord.Token)],
                            With: [new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer))]),
                        Binding: "#2")),
                Steps(new Ir.LoseLife(Player(Ir.PlayerKind.ThatPlayer), 2), new Ir.Draw(You, 2))],
            Chooser: new Ir.Reference(null, "that player")));
}
