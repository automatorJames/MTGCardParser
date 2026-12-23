namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bazaar of Wonders, held whole with what it means.</summary>
/// <exampledoc>Bazaar of Wonders</exampledoc>
[WholeLine]
public class BazaarOfWondersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player casts a spell, counter it if a card with the same name is in a graveyard or a nontoken permanent with the same name is on the battlefield"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyPlayer),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]), Binding: "#1")),
        new Ir.Conditional(
            new Ir.Or(
                [
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "it"))],
                                Zone: new("Graveyard")))),
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Permanent],
                                [Not(TokenWord.Token)],
                                With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "it"))])))]),
            new Ir.CounterSpell(new Ir.Reference("#1", "it"))));
}
