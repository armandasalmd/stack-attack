using System.Collections.Immutable;
using StackAttack.Game.Rules.PowerCards;
using static StackAttack.Game.Rules.RejectionReason;

namespace StackAttack.Game.Rules;

/// <summary>
/// The base rule set (ADR 0007): deal, swap phase, first player, plays, pick up, drawing, the reserve,
/// finishing, forfeit and the end of the match. House rules wrap it as decorators (see
/// <see cref="RulesFactory"/>); power cards come from the injected effect table (Strategy).
/// </summary>
/// <remarks>
/// Legal moves and Apply share one validation method (<see cref="CheckPlay"/>): <see cref="LegalMoves"/>
/// lists every candidate play that passes it, so the two can't disagree.
/// </remarks>
internal sealed class HybridRules(RuleOptions options, IReadOnlyDictionary<Rank, ICardEffect> effects) : IRules
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 5;
    private const int CardsPerLayer = 3;
    private const int HandSize = 3;

    /// <summary>Where the current player must play from: hand first, then face-up cards, then blind cards.</summary>
    private enum PlayFrom
    {
        Hand,
        FaceUp,
        Blind,
    }

    // ---------------------------------------------------------------- deal

    public MatchState NewMatch(int playerCount, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(playerCount, MinPlayers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(playerCount, MaxPlayers);

        var deck = new Queue<Card>(Deck.Shuffle(Deck.Standard(), random));

        // Deal like at a table: a layer at a time, one card to each player in turn.
        ImmutableList<Card>[] DealLayer()
        {
            var layer = Enumerable.Range(0, playerCount).Select(_ => new List<Card>()).ToArray();
            for (var round = 0; round < CardsPerLayer; round++)
            {
                foreach (var cards in layer)
                {
                    cards.Add(deck.Dequeue());
                }
            }
            return [.. layer.Select(cards => cards.ToImmutableList())];
        }

        var blind = DealLayer();
        var faceUp = DealLayer();
        var hands = DealLayer();

        var players = Enumerable.Range(0, playerCount)
            .Select(i => new PlayerState(Seat: i + 1, Hand: hands[i], FaceUp: faceUp[i], Blind: blind[i]))
            .ToImmutableList();

        return new MatchState(
            Phase: MatchPhase.Swapping,
            Players: players,
            Stack: [],
            DrawPile: [.. deck],
            BurnedCount: 0,
            CurrentSeat: null,
            ExtraPlay: ExtraPlay.None,
            Options: options);
    }

    // ---------------------------------------------------------------- legal moves

    public IReadOnlyList<Move> LegalMoves(MatchState state, int seat)
    {
        EnsureSameOptions(state);
        if (state.Phase == MatchPhase.Finished || !state.HasSeat(seat) || state.Player(seat).IsFinished)
        {
            return [];
        }

        var player = state.Player(seat);
        var moves = new List<Move>();

        if (state.Phase == MatchPhase.Swapping)
        {
            if (!player.SwapConfirmed)
            {
                moves.AddRange(
                    from handCard in player.Hand
                    from faceUpCard in player.FaceUp
                    select new SwapCards(seat, handCard, faceUpCard));
                moves.Add(new ConfirmSwap(seat));
            }
        }
        else if (state.CurrentSeat == seat)
        {
            moves.AddRange(LegalPlays(state, player));
            if (state.ExtraPlay == ExtraPlay.Optional)
            {
                moves.Add(new EndTurn(seat));
            }
            if (!state.Stack.IsEmpty)
            {
                moves.Add(new PickUp(seat));
            }
        }

        moves.Add(new Forfeit(seat));
        return moves;
    }

    private IEnumerable<Move> LegalPlays(MatchState state, PlayerState player)
    {
        var from = From(player);
        if (from == PlayFrom.Blind)
        {
            // Any blind card may be flipped; whether it is played or picked up is decided when it is turned.
            return Enumerable.Range(0, player.Blind.Count).Select(i => new FlipBlindCard(player.Seat, i));
        }

        var source = from == PlayFrom.Hand ? CardSource.Hand : CardSource.FaceUp;

        // Every non-empty subset of each rank's cards is a candidate (at most 2^4 - 1 = 15 per rank).
        // Keep the ones the shared validation accepts.
        return player.Cards(source).GroupBy(card => card.Rank)
            .SelectMany(group => NonEmptySubsets(group.ToList()))
            .Select(cards => new PlayCards(player.Seat, source, cards))
            .Where(play => CheckPlay(state, play) is null);
    }

    private static IEnumerable<IReadOnlyList<Card>> NonEmptySubsets(List<Card> cards)
    {
        // Each bit of mask says whether cards[i] is in the subset.
        for (var mask = 1; mask < 1 << cards.Count; mask++)
        {
            yield return [.. cards.Where((_, i) => (mask & (1 << i)) != 0)];
        }
    }

    // ---------------------------------------------------------------- apply

    public ApplyResult Apply(MatchState state, Move move)
    {
        EnsureSameOptions(state);
        if (state.Phase == MatchPhase.Finished)
        {
            return new ApplyResult.Rejected(MatchOver);
        }
        if (!state.HasSeat(move.Seat))
        {
            return new ApplyResult.Rejected(UnknownSeat);
        }
        if (state.Player(move.Seat).IsFinished)
        {
            return new ApplyResult.Rejected(AlreadyFinished);
        }

        return move switch
        {
            Forfeit => ApplyForfeit(state, move.Seat),
            SwapCards swap when state.Phase == MatchPhase.Swapping => ApplySwap(state, swap),
            ConfirmSwap confirm when state.Phase == MatchPhase.Swapping => ApplyConfirm(state, confirm.Seat),
            SwapCards or ConfirmSwap => new ApplyResult.Rejected(WrongPhase),
            _ when state.Phase != MatchPhase.Playing => new ApplyResult.Rejected(WrongPhase),
            _ when state.CurrentSeat != move.Seat => new ApplyResult.Rejected(NotYourTurn),
            PlayCards play => ApplyPlay(state, play),
            FlipBlindCard flip => ApplyFlip(state, flip),
            EndTurn => ApplyEndTurn(state, move.Seat),
            PickUp => ApplyPickUp(state, move.Seat),
            _ => throw new ArgumentException($"Unknown move type {move.GetType().Name}.", nameof(move)),
        };
    }

    private static ApplyResult ApplyForfeit(MatchState state, int seat)
    {
        var ended = EndMatch(state, loser: seat);
        return new ApplyResult.Accepted(ended, [new PlayerForfeited(seat), new MatchEnded(seat)]);
    }

    private static ApplyResult ApplySwap(MatchState state, SwapCards swap)
    {
        var player = state.Player(swap.Seat);
        if (player.SwapConfirmed)
        {
            return new ApplyResult.Rejected(AlreadyConfirmed);
        }
        if (!player.Hand.Contains(swap.HandCard))
        {
            return new ApplyResult.Rejected(CardNotInHand);
        }
        if (!player.FaceUp.Contains(swap.FaceUpCard))
        {
            return new ApplyResult.Rejected(CardNotFaceUp);
        }

        var swapped = player with
        {
            Hand = player.Hand.Replace(swap.HandCard, swap.FaceUpCard),
            FaceUp = player.FaceUp.Replace(swap.FaceUpCard, swap.HandCard),
        };
        return new ApplyResult.Accepted(state.WithPlayer(swapped), [new CardsSwapped(swap.Seat, swap.HandCard, swap.FaceUpCard)]);
    }

    private ApplyResult ApplyConfirm(MatchState state, int seat)
    {
        if (state.Player(seat).SwapConfirmed)
        {
            return new ApplyResult.Rejected(AlreadyConfirmed);
        }

        state = state.WithPlayer(state.Player(seat) with { SwapConfirmed = true });
        List<MatchEvent> events = [new SwapConfirmed(seat)];

        if (state.Players.All(p => p.SwapConfirmed))
        {
            var first = FirstSeat(state);
            state = state with { Phase = MatchPhase.Playing, CurrentSeat = first, ExtraPlay = ExtraPlay.None };
            events.Add(new PlayStarted(first));
        }
        return new ApplyResult.Accepted(state, events);
    }

    /// <summary>The seat holding the lowest non-power card in hand; ties (and nobody holding one) go to the lower seat.</summary>
    private int FirstSeat(MatchState state)
    {
        var candidates =
            from player in state.Players
            from card in player.Hand
            where !Effect(card.Rank).IsPowerCard
            orderby card.Rank, player.Seat
            select player.Seat;

        return candidates.DefaultIfEmpty(1).First();
    }

    private ApplyResult ApplyPlay(MatchState state, PlayCards play)
    {
        if (CheckPlay(state, play) is { } reason)
        {
            return new ApplyResult.Rejected(reason);
        }

        var player = state.Player(play.Seat).Without(play.Source, play.Cards);
        var events = new List<MatchEvent>();
        return new ApplyResult.Accepted(PutOnStack(state.WithPlayer(player), play.Seat, play.Cards, events), events);
    }

    private ApplyResult ApplyFlip(MatchState state, FlipBlindCard flip)
    {
        var player = state.Player(flip.Seat);
        switch (From(player))
        {
            case PlayFrom.Hand:
                return new ApplyResult.Rejected(MustPlayFromHand);
            case PlayFrom.FaceUp:
                return new ApplyResult.Rejected(MustPlayFaceUpFirst);
        }
        if (flip.Index < 0 || flip.Index >= player.Blind.Count)
        {
            return new ApplyResult.Rejected(NoSuchBlindCard);
        }

        var card = player.Blind[flip.Index];
        state = state.WithPlayer(player with { Blind = player.Blind.RemoveAt(flip.Index) });
        List<MatchEvent> events = [new BlindCardFlipped(flip.Seat, card)];

        if (CanGoOn(state.Stack, card.Rank))
        {
            return new ApplyResult.Accepted(PutOnStack(state, flip.Seat, [card], events), events);
        }

        // Not playable: the player picks up the stack together with the flipped card.
        state = state with { Stack = state.Stack.Add(card) };
        return new ApplyResult.Accepted(PickUpStack(state, flip.Seat, events), events);
    }

    private static ApplyResult ApplyEndTurn(MatchState state, int seat) =>
        state.ExtraPlay == ExtraPlay.Optional
            ? new ApplyResult.Accepted(PassTurn(state, seat), [])
            : new ApplyResult.Rejected(NoExtraPlayToEnd);

    private static ApplyResult ApplyPickUp(MatchState state, int seat)
    {
        if (state.Stack.IsEmpty)
        {
            return new ApplyResult.Rejected(CannotPassOnEmptyStack);
        }

        var events = new List<MatchEvent>();
        return new ApplyResult.Accepted(PickUpStack(state, seat, events), events);
    }

    // ---------------------------------------------------------------- shared steps

    /// <summary>
    /// The validation shared by Apply and LegalMoves. Returns null when the play is allowed.
    /// The order of checks decides which reason a player sees when several apply.
    /// </summary>
    private RejectionReason? CheckPlay(MatchState state, PlayCards play)
    {
        var cards = play.Cards;
        if (cards.Count == 0)
        {
            return NoCards;
        }
        if (cards.Distinct().Count() != cards.Count)
        {
            return DuplicateCards;
        }
        if (cards.Any(c => c.Rank != cards[0].Rank))
        {
            return MixedRanks;
        }

        var player = state.Player(play.Seat);
        var from = From(player);
        if (from == PlayFrom.Hand && play.Source != CardSource.Hand)
        {
            return MustPlayFromHand;
        }
        if (from == PlayFrom.Blind)
        {
            return MustFlipBlindCard;
        }

        if (!cards.All(player.Cards(play.Source).Contains))
        {
            return play.Source == CardSource.Hand ? CardNotInHand : CardNotFaceUp;
        }

        return CanGoOn(state.Stack, cards[0].Rank) ? null : TooLow;
    }

    /// <summary>The core ordering: equal or higher than the top card, unless a power card says otherwise.</summary>
    private bool CanGoOn(ImmutableList<Card> stack, Rank rank)
    {
        if (stack.IsEmpty || Effect(rank).PlaysOnAnything)
        {
            return true;
        }
        var top = stack[^1].Rank;
        return Effect(top).AnythingMayFollow || rank >= top;
    }

    /// <summary>
    /// Cards that already left the player go onto the stack, then the power card (if any) acts, the
    /// player draws back up to 3, and the turn either continues or passes.
    /// </summary>
    private MatchState PutOnStack(MatchState state, int seat, IReadOnlyList<Card> cards, List<MatchEvent> events)
    {
        state = state with { Stack = state.Stack.AddRange(cards) };
        events.Add(new CardsPlayed(seat, cards));

        var extraPlay = ExtraPlay.None;
        switch (Effect(cards[0].Rank).After)
        {
            case AfterPlay.Burn:
                events.Add(new StackBurned(seat, state.Stack.Count));
                state = state.WithStackBurned();
                extraPlay = ExtraPlay.Required;
                break;
            case AfterPlay.MayPlayAgain:
                extraPlay = ExtraPlay.Optional;
                break;
        }

        state = Draw(state, seat, events);
        return ContinueOrPass(state, seat, extraPlay, events);
    }

    private static MatchState PickUpStack(MatchState state, int seat, List<MatchEvent> events)
    {
        var player = state.Player(seat);
        events.Add(new StackPickedUp(seat, state.Stack.Count));
        state = state.WithPlayer(player with { Hand = player.Hand.AddRange(state.Stack) }) with { Stack = [] };
        return PassTurn(state, seat);
    }

    /// <summary>
    /// Draw back up to 3 cards while the draw pile lasts. This runs after every play rather than once at
    /// the end of the turn, so an extra play never starts from an empty hand while cards are left to draw
    /// (which would leave the player with nothing they are allowed to play).
    /// </summary>
    private static MatchState Draw(MatchState state, int seat, List<MatchEvent> events)
    {
        var player = state.Player(seat);
        var count = Math.Min(HandSize - player.Hand.Count, state.DrawPile.Count);
        if (count <= 0)
        {
            return state;
        }

        events.Add(new CardsDrawn(seat, count));
        var drawn = state.DrawPile.GetRange(0, count); // index 0 is the top of the draw pile
        return state.WithPlayer(player with { Hand = player.Hand.AddRange(drawn) }) with
        {
            DrawPile = state.DrawPile.RemoveRange(0, count),
        };
    }

    /// <summary>
    /// After a play: a player with no cards left finishes (and the match may end); otherwise they play
    /// again if the play earned it, or the turn passes.
    /// </summary>
    private static MatchState ContinueOrPass(MatchState state, int seat, ExtraPlay extraPlay, List<MatchEvent> events)
    {
        var player = state.Player(seat);
        if (player.HasCards)
        {
            return extraPlay == ExtraPlay.None ? PassTurn(state, seat) : state.WithExtraPlay(seat, extraPlay);
        }

        var place = state.Players.Count(p => p.IsFinished) + 1;
        state = state.WithPlayer(player with { Place = place });
        events.Add(new PlayerFinished(seat, place));

        var stillPlaying = state.Players.Where(p => !p.IsFinished).ToList();
        if (stillPlaying.Count == 1)
        {
            var loser = stillPlaying[0].Seat;
            events.Add(new MatchEnded(loser));
            return EndMatch(state, loser);
        }
        return PassTurn(state, seat);
    }

    /// <summary>The turn goes to the next seat, in seat order and wrapping round, that has not finished.</summary>
    private static MatchState PassTurn(MatchState state, int seat)
    {
        var next = seat;
        do
        {
            next = next % state.Players.Count + 1;
        }
        while (state.Player(next).IsFinished);

        return state with { CurrentSeat = next, ExtraPlay = ExtraPlay.None };
    }

    /// <summary>The loser takes the last place; players who were still holding cards get no place.</summary>
    private static MatchState EndMatch(MatchState state, int loser) =>
        state.WithPlayer(state.Player(loser) with { Place = state.Players.Count }) with
        {
            Phase = MatchPhase.Finished,
            CurrentSeat = null,
            ExtraPlay = ExtraPlay.None,
            Loser = loser,
        };

    private static PlayFrom From(PlayerState player) =>
        !player.Hand.IsEmpty ? PlayFrom.Hand
        : !player.FaceUp.IsEmpty ? PlayFrom.FaceUp
        : PlayFrom.Blind;

    /// <summary>
    /// A match keeps the options it was dealt with; using it with an engine built from other options is
    /// a bug in the caller (the game service builds the engine from <c>state.Options</c>).
    /// </summary>
    private void EnsureSameOptions(MatchState state)
    {
        if (state.Options != options)
        {
            throw new ArgumentException("The match was dealt with other rule options than this engine was built from.", nameof(state));
        }
    }

    private ICardEffect Effect(Rank rank) => effects.GetValueOrDefault(rank, OrdinaryCard.Instance);
}
