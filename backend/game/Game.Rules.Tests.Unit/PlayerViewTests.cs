using System.Text.Json;
using static StackAttack.Game.Rules.Tests.Unit.Support.Given;

namespace StackAttack.Game.Rules.Tests.Unit;

public class PlayerViewTests
{
    private static readonly MatchState State =
        Playing(Seat(1, hand: "3H 9C", faceUp: "4S", blind: "2C 2D"), Seat(2, hand: "6H 7C JD", faceUp: "8S AC", blind: "3C")) with
        {
            Stack = Pile("QH"),
            DrawPile = Pile("KC KD"),
            BurnedCount = 4,
        };

    [Fact]
    public void A_player_sees_their_own_hand_every_face_up_card_and_the_stack()
    {
        var view = PlayerView.For(State, 1);

        Assert.Equal(1, view.Seat);
        Assert.Equal(Many("3H 9C"), view.Hand);
        Assert.Equal(Many("QH"), view.Stack);
        Assert.Equal(Many("8S AC"), view.Seats[1].FaceUp);
        Assert.Equal(Many("4S"), view.Seats[0].FaceUp);
    }

    [Fact]
    public void Hidden_cards_are_shown_only_as_counts()
    {
        var view = PlayerView.For(State, 1);

        Assert.Equal(3, view.Seats[1].HandCount);
        Assert.Equal(1, view.Seats[1].BlindCount);
        Assert.Equal(2, view.Seats[0].BlindCount);
        Assert.Equal(2, view.DrawPileCount);
        Assert.Equal(4, view.BurnedCount);
        Assert.Equal(1, view.CurrentSeat);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void The_view_never_contains_another_players_hand_any_blind_card_or_the_draw_pile(int seat)
    {
        // Serialise the whole view, so a hidden card leaking through any property (now or added later) fails.
        var json = JsonSerializer.Serialize(PlayerView.For(State, seat));

        var hidden = State.Players.Where(p => p.Seat != seat).SelectMany(p => p.Hand)
            .Concat(State.Players.SelectMany(p => p.Blind))
            .Concat(State.DrawPile);

        Assert.All(hidden, card => Assert.DoesNotContain(JsonSerializer.Serialize(card), json));
        Assert.All(State.Player(seat).Hand, card => Assert.Contains(JsonSerializer.Serialize(card), json));
    }

    [Fact]
    public void An_unknown_seat_has_no_view() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PlayerView.For(State, 3));
}
