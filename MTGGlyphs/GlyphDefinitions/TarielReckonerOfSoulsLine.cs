namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tariel, Reckoner of Souls, held whole with what it means.</summary>
/// <exampledoc>Tariel, Reckoner of Souls</exampledoc>
[WholeLine]
public class TarielReckonerOfSoulsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: choose a creature card at random from target opponent's graveyard. put that card onto the battlefield under your control"];

    // The random card of the targeted opponent's graveyard.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature, Ir.Manner.AtRandom],
                    Zone: new("Graveyard", Player(Ir.PlayerKind.TargetOpponent)))),
            new("Battlefield"),
            UnderControlOf: You));
}
