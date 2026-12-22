using System.Collections.Concurrent;
using System.Threading.Channels;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Rules;
using GameMessage = StackAttack.Game.Messages.GameMessage;
using MatchView = StackAttack.Game.Messages.MatchView;

namespace StackAttack.Game.Api.Matches;

/// <summary>One room and, once it starts, its match: an actor (ADR 0005, section 2).</summary>
/// <remarks>
/// <para>
/// <b>How the actor works.</b> Nothing outside changes the room directly. Each public method puts a piece of work
/// in the inbox (a <see cref="Channel{T}"/>) and returns a task for the answer. One task, <see cref="RunAsync"/>,
/// takes work out and finishes each piece before the next. So two players joining at once, a timer running out
/// and an intent can never overlap, and the private methods below need no locks.
/// </para>
/// <para>
/// The room tells its players about every change itself, from the actor, so everyone gets the same changes in the
/// same order. Sending only queues a message, so a slow player doesn't hold up the room.
/// </para>
/// <para>
/// The methods take no <see cref="CancellationToken"/> on purpose: work in the inbox is always carried out, so a
/// caller that stopped waiting would not know whether, say, its player got a seat.
/// </para>
/// </remarks>
public sealed class Room
{
    // Unbounded is fine: a connection waits for each answer before it reads its next message, so the inbox never
    // holds more than about one item per connected player.
    private readonly Channel<Func<Task>> _inbox =
        Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions { SingleReader = true });

    private readonly ConcurrentDictionary<PlayerIdentity, Room> _roomByPlayer;
    private readonly ConnectionRegistry _connections;
    private readonly IMatchStore _store;
    private readonly IMatchSeedGenerator _seeds;
    private readonly TimeProvider _time;
    private readonly TimeSpan _seatHoldTime;
    private readonly Action<Room> _onClosed;
    private readonly ILogger _logger;

    // Everything below is changed only by the actor's task. _state is volatile so that other threads reading
    // Snapshot see the newest one; it is immutable, so they can't see it half changed.
    private volatile RoomSnapshot _state;
    private readonly Dictionary<PlayerIdentity, SeatHold> _holds = [];
    private IRules? _rules;
    private bool _closed;

    /// <param name="initial">The room with every seat free.</param>
    /// <param name="roomByPlayer">
    /// Which room each player is in, shared by all rooms. A room adds a player when it seats them and removes them
    /// when it frees the seat. Adding is atomic, so a player joining two rooms at once gets into only one.
    /// </param>
    /// <param name="onClosed">Called once, by the actor, when the last player has left.</param>
    internal Room(
        RoomSnapshot initial,
        ConcurrentDictionary<PlayerIdentity, Room> roomByPlayer,
        ConnectionRegistry connections,
        IMatchStore store,
        IMatchSeedGenerator seeds,
        TimeProvider time,
        TimeSpan seatHoldTime,
        Action<Room> onClosed,
        ILogger logger)
    {
        _state = initial;
        _roomByPlayer = roomByPlayer;
        _connections = connections;
        _store = store;
        _seeds = seeds;
        _time = time;
        _seatHoldTime = seatHoldTime;
        _onClosed = onClosed;
        _logger = logger;
        Code = initial.Code;
    }

    public string Code { get; }

    /// <summary>The room as it is now. It may be out of date by the time you act on it; the methods below never are.</summary>
    public RoomSnapshot Snapshot => _state;

    /// <summary>Finishes when the actor's task has ended: the room closed or the host stopped.</summary>
    public Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>Marks the player as ready or not. Once the room is full and everyone is ready, the match starts.</summary>
    public Task<SetReadyResult> SetReadyAsync(PlayerIdentity player, bool isReady) =>
        AskAsync(() => SetReady(player, isReady), ifClosed: SetReadyResult.NotInRoom);

    /// <summary>
    /// Gives an intent to the rules engine. If it is accepted, every player gets their new view. The caller must take the intent's seat from
    /// <see cref="RoomSnapshot.SeatOf"/>, never from the client.
    /// </summary>
    /// <returns>The engine's answer, or <c>null</c> if no match has started or the room is closed.</returns>
    public Task<ApplyResult?> ApplyAsync(Intent intent) => AskAsync(() => Apply(intent), ifClosed: null);

    internal Task<JoinResult> JoinAsync(PlayerIdentity player) =>
        AskAsync(() => Join(player), ifClosed: new JoinResult.Refused(JoinRefusal.UnknownCode));

    internal Task<LeaveResult> LeaveAsync(PlayerIdentity player) =>
        AskAsync(() => Leave(player), ifClosed: LeaveResult.NotInRoom);

    /// <summary>
    /// The player's connection dropped: unless a match is running, hold their seat for a while, then free it. Before
    /// the match they are also no longer ready, so it can't start without them.
    /// </summary>
    internal Task PlayerDisconnectedAsync(PlayerIdentity player) => AskAsync(() => HoldSeat(player));

    /// <summary>The player is back: their seat is no longer about to be freed, and they get the current state.</summary>
    internal Task PlayerConnectedAsync(PlayerIdentity player) => AskAsync(() => PlayerReturned(player));

    internal void Start() => Completion = Task.Run(RunAsync);

    /// <summary>
    /// Stops accepting work. The actor finishes what is already in its inbox and ends; await
    /// <see cref="Completion"/> for that.
    /// </summary>
    internal void Stop() => _inbox.Writer.TryComplete();

    private async Task RunAsync()
    {
        // Ends once the inbox is completed (by Stop or CloseAsync) and empty.
        await foreach (var work in _inbox.Reader.ReadAllAsync())
        {
            await work();
        }

        EndAllHolds();
    }

    // For work without an answer. The task still finishes only when the work is done; a closed room ignores it.
    private Task AskAsync(Action work) =>
        AskAsync(() => { work(); return true; }, ifClosed: false);

    // Queues work for the actor and returns a task for its answer. A closed room answers ifClosed instead.
    private Task<T> AskAsync<T>(Func<T> work, T ifClosed)
    {
        // RunContinuationsAsynchronously: otherwise the caller's code after its await would run right here on the
        // actor's task and hold up the room.
        var answer = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        var queued = _inbox.Writer.TryWrite(async () =>
        {
            // The room may have closed while this was waiting in the inbox.
            if (_closed)
            {
                answer.SetResult(ifClosed);
                return;
            }

            try
            {
                var before = _state;
                var result = work();
                if (_state.IsEmpty)
                {
                    await CloseAsync();
                }
                else if (!ReferenceEquals(_state, before)) // immutable: a change is always a new object
                {
                    await SaveAsync();
                }

                // Only now, so the caller sees a room that is saved, or closed if this was the last player.
                answer.SetResult(result);
            }
            catch (Exception e)
            {
                // The caller gets the error. The actor carries on: one bad request must not end the room.
                answer.SetException(e);
            }
        });

        return queued ? answer.Task : Task.FromResult(ifClosed);
    }

    private JoinResult Join(PlayerIdentity player)
    {
        if (_state.SeatOf(player) is { } current)
        {
            SendEverythingTo(player, current); // the answer to their request, though nothing changed
            return new JoinResult.Joined(this, current);
        }

        if (_state.Match is not null)
        {
            return new JoinResult.Refused(JoinRefusal.MatchStarted);
        }

        if (_state.LowestFreeSeat is not { } seat)
        {
            return new JoinResult.Refused(JoinRefusal.RoomFull);
        }

        if (!_roomByPlayer.TryAdd(player, this))
        {
            return new JoinResult.Refused(JoinRefusal.AlreadyInAnotherRoom);
        }

        _state = _state.WithPlayer(seat, player);
        SendRoomState();
        return new JoinResult.Joined(this, seat);
    }

    private LeaveResult Leave(PlayerIdentity player)
    {
        if (_state.SeatOf(player) is not { } seat)
        {
            return LeaveResult.NotInRoom;
        }

        if (_state.IsMatchRunning)
        {
            return LeaveResult.MatchRunning;
        }

        EndHold(player);
        var left = _state.WithoutPlayer(seat);
        if (left.OwnerSeat == seat && left.LowestTakenSeat is { } newOwner)
        {
            left = left with { OwnerSeat = newOwner };
        }

        _state = left;
        _roomByPlayer.TryRemove(player, out _);
        SendRoomState();
        return LeaveResult.Left;
    }

    private void PlayerReturned(PlayerIdentity player)
    {
        // This notice can be late: the connection it is about may already have been replaced, and the newer one
        // dropped. Then the player is offline and their hold must go on.
        if (_connections.Find(player) is not null)
        {
            EndHold(player);
            if (_state.SeatOf(player) is { } seat)
            {
                SendEverythingTo(player, seat);
            }
        }
    }

    private void HoldSeat(PlayerIdentity player)
    {
        // The player can be back before we hear about the drop, because the old connection takes a moment to
        // close. PlayerConnectedAsync may then have run already, so a timer started now would never be stopped.
        if (_state.SeatOf(player) is not { } seat || _state.IsMatchRunning || _connections.Find(player) is not null)
        {
            return;
        }

        if (_state.Match is null && _state.ReadySeats.Contains(seat))
        {
            _state = _state.WithReady(seat, false);
            SendRoomState();
        }

        EndHold(player); // a new drop gets the full time again
        var hold = new SeatHold();
        // The callback runs on a thread-pool thread, so it only puts work in the inbox.
        hold.Timer = _time.CreateTimer(
            _ => AskAsync(() => HoldRanOut(player, hold)), null, _seatHoldTime, Timeout.InfiniteTimeSpan);
        _holds[player] = hold;
    }

    private void HoldRanOut(PlayerIdentity player, SeatHold hold)
    {
        // Stopping a timer doesn't take back work it has already queued. So an old timer can still get here after
        // the player returned, and maybe dropped again: only the player's current hold may free the seat.
        if (_holds.GetValueOrDefault(player) != hold)
        {
            return;
        }

        EndHold(player);
        // Back just in time: connected, but PlayerConnectedAsync is still behind us in the inbox.
        if (_connections.Find(player) is not null)
        {
            return;
        }

        _logger.LogInformation("Player {PlayerId} did not return to room {RoomCode}.", player.PlayerId, Code);
        Leave(player);
    }

    private void EndHold(PlayerIdentity player)
    {
        if (_holds.Remove(player, out var hold))
        {
            hold.Timer?.Dispose();
        }
    }

    private void EndAllHolds()
    {
        foreach (var player in _holds.Keys.ToList())
        {
            EndHold(player);
        }
    }

    private SetReadyResult SetReady(PlayerIdentity player, bool isReady)
    {
        if (_state.SeatOf(player) is not { } seat)
        {
            return SetReadyResult.NotInRoom;
        }

        if (_state.Match is not null)
        {
            return SetReadyResult.MatchStarted;
        }

        _state = _state.WithReady(seat, isReady);
        SendRoomState();
        if (_state.IsEveryoneReady)
        {
            StartMatch();
        }

        return SetReadyResult.Done;
    }

    private void StartMatch()
    {
        var seed = _seeds.Next();
        // With the seed and the intents, a match that went wrong can be replayed.
        _logger.LogInformation(
            "Match in room {RoomCode} starts with {PlayerCount} players and seed {Seed}.", Code, _state.Seats.Count, seed);

        _rules = RulesFactory.Create(RuleOptions.Default);
        _state = _state with { Match = _rules.NewMatch(_state.Seats.Count, new Random(seed)) };
        EndAllHolds(); // from here on every seat is kept
        SendMatchViews([]);
    }

    private ApplyResult? Apply(Intent intent)
    {
        if (_rules is null || _state.Match is null)
        {
            return null;
        }

        var result = _rules.Apply(_state.Match, intent);
        if (result is ApplyResult.Accepted accepted)
        {
            _state = _state with { Match = accepted.State };
            SendMatchViews(accepted.Events);
            if (!_state.IsMatchRunning)
            {
                SendToAll(_ => MessageMapper.ToMatchFinished(accepted.State));
                HoldOfflineSeats();
            }
        }

        return result;
    }

    // The match just finished. Its seats were kept no matter what, so players who are offline now have no timer yet.
    private void HoldOfflineSeats()
    {
        foreach (var player in _state.Seats.OfType<PlayerIdentity>())
        {
            HoldSeat(player); // does nothing for a connected player
        }
    }

    private void SendRoomState() => SendToAll(seat => MessageMapper.ToRoomState(_state, seat));

    private void SendMatchViews(IReadOnlyList<MatchEvent> events) => SendToAll(seat => ViewFor(seat, events));

    // For a player who just joined again or reconnected: the room and, if there is one, the match and its result.
    private void SendEverythingTo(PlayerIdentity player, int seat)
    {
        if (_connections.Find(player) is not { } connection)
        {
            return;
        }

        connection.Send(MessageMapper.ToRoomState(_state, seat));
        if (_state.Match is not { } match)
        {
            return;
        }

        connection.Send(ViewFor(seat, events: []));
        if (!_state.IsMatchRunning)
        {
            connection.Send(MessageMapper.ToMatchFinished(match));
        }
    }

    // Only called once a match has started, so there are rules and a match.
    private MatchView ViewFor(int seat, IReadOnlyList<MatchEvent> events) =>
        MessageMapper.ToMatchView(_state.Match!, seat, _state.Names, _rules!.LegalMoves(_state.Match!, seat), events);

    // Each player gets their own message, made for their seat. Players who are offline are skipped: they get the
    // current state when they are back.
    private void SendToAll(Func<int, GameMessage> messageFor)
    {
        for (var seat = 1; seat <= _state.Seats.Count; seat++)
        {
            if (_state.Seats[seat - 1] is { } player && _connections.Find(player) is { } connection)
            {
                connection.Send(messageFor(seat));
            }
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            await _store.SaveAsync(_state);
        }
        catch (Exception e)
        {
            // The actor's own state is the real one and is still correct. The next save writes all of it again.
            _logger.LogError(e, "Saving room {RoomCode} failed.", Code);
        }
    }

    private async Task CloseAsync()
    {
        _closed = true;
        Stop();
        try
        {
            await _store.DeleteAsync(Code);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Deleting room {RoomCode} from the store failed.", Code);
        }

        _onClosed(this);
    }

    // One period of holding a dropped player's seat. A class, so each hold is only equal to itself.
    private sealed class SeatHold
    {
        public ITimer? Timer { get; set; }
    }
}
