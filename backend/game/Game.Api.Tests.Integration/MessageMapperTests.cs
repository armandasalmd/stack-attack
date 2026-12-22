using StackAttack.Game.Api.Matches;
using Wire = StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Tests.Integration;

public class MessageMapperTests
{
    // MessageMapper maps enums by member name, so a name missing on the wire side would only fail at runtime.
    [Theory]
    [InlineData(typeof(Rules.Rank), typeof(Wire.Rank))]
    [InlineData(typeof(Rules.Suit), typeof(Wire.Suit))]
    [InlineData(typeof(Rules.CardSource), typeof(Wire.CardSource))]
    [InlineData(typeof(Rules.MatchPhase), typeof(Wire.MatchPhase))]
    [InlineData(typeof(Rules.ExtraPlay), typeof(Wire.ExtraPlay))]
    public void Enums_have_the_same_names_on_the_wire(Type rules, Type wire) =>
        Assert.Equal(Enum.GetNames(rules), Enum.GetNames(wire));

    [Fact]
    public void Every_refusal_has_a_reason_on_the_wire()
    {
        IEnumerable<Enum> refusals =
        [
            .. Enum.GetValues<Rules.RejectionReason>().Cast<Enum>(),
            .. Enum.GetValues<JoinRefusal>().Cast<Enum>(),
            .. Enum.GetValues<LeaveResult>().Where(r => r != LeaveResult.Left).Cast<Enum>(),
            .. Enum.GetValues<SetReadyResult>().Where(r => r != SetReadyResult.Done).Cast<Enum>(),
        ];

        Assert.All(refusals, refusal => Assert.Equal(refusal.ToString(), MessageMapper.ToReason(refusal).ToString()));
    }
}
