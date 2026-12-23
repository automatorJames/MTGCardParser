namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tragic Arrogance, held whole with what it means.</summary>
/// <exampledoc>Tragic Arrogance</exampledoc>
[WholeLine]
public class TragicArroganceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each player, you choose from among the permanents that player controls an artifact, a creature, an enchantment, and a planeswalker. then each player sacrifices all other nonland permanents they control"];

    // For each player, you choose an artifact, creature, enchantment, and planeswalker they control; each player sacrifices all other nonland permanents they control.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                Steps(
                    new Ir.ChooseCards(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, ThisCard),
                        1,
                        new([CardType.Artifact], Controller: YouControl),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent], Controller: YouControl))),
                    new Ir.ChooseCards(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, ThisCard),
                        1,
                        new([CardType.Creature], Controller: YouControl),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent], Controller: YouControl))),
                    new Ir.ChooseCards(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, ThisCard),
                        1,
                        new([CardType.Enchantment], Controller: YouControl),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent], Controller: YouControl))),
                    new Ir.ChooseCards(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, ThisCard),
                        1,
                        new([CardType.Planeswalker], Controller: YouControl),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent], Controller: YouControl))))),
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.Sacrifice(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Permanent], [Not(CardType.Land), Not(Ir.Provenance.Chosen)], YouControl))))));
}
