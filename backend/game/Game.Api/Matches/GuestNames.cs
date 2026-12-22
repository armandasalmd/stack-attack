using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using StackAttack.Game.Api.Sockets;

namespace StackAttack.Game.Api.Matches;

/// <summary>Friendly names such as "Brave Otter" for guests, until profiles bring real ones in Stage 3.</summary>
/// <remarks>
/// The name is worked out from the player's id, so a guest always has the same one and nothing is stored. It says
/// nothing useful about the id: there are far more ids than names, and the id is a random UUID.
/// </remarks>
public static class GuestNames
{
    // Changing a list renames guests, which is harmless.
    private static readonly string[] Adjectives =
    [
        "Bold", "Brave", "Breezy", "Bright", "Bubbly", "Calm", "Cheerful", "Clever", "Cosmic", "Cosy",
        "Curious", "Daring", "Dashing", "Dizzy", "Eager", "Fancy", "Fearless", "Fluffy", "Friendly", "Gentle",
        "Giddy", "Golden", "Happy", "Humble", "Jolly", "Jumpy", "Kind", "Lively", "Lucky", "Merry",
        "Mighty", "Nimble", "Noble", "Patient", "Playful", "Plucky", "Polite", "Proud", "Quick", "Quiet",
        "Shiny", "Silver", "Sleepy", "Sneaky", "Speedy", "Sunny", "Swift", "Witty", "Zany", "Zippy",
    ];

    private static readonly string[] Animals =
    [
        "Alpaca", "Badger", "Beaver", "Bison", "Camel", "Cheetah", "Crane", "Dolphin", "Eagle", "Falcon",
        "Ferret", "Finch", "Fox", "Gazelle", "Gecko", "Hamster", "Hare", "Hedgehog", "Heron", "Ibex",
        "Jaguar", "Koala", "Lemur", "Leopard", "Lynx", "Magpie", "Marmot", "Meerkat", "Moose", "Narwhal",
        "Newt", "Ocelot", "Octopus", "Otter", "Owl", "Panda", "Panther", "Pelican", "Penguin", "Puffin",
        "Quokka", "Rabbit", "Raccoon", "Raven", "Robin", "Seal", "Tiger", "Turtle", "Walrus", "Wombat",
    ];

    /// <summary>The player's name. Two players can have the same one.</summary>
    public static string For(PlayerIdentity player)
    {
        // Not string.GetHashCode: that gives another number each time the service starts.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(player.PlayerId));
        var adjective = BinaryPrimitives.ReadUInt32LittleEndian(hash) % (uint)Adjectives.Length;
        var animal = BinaryPrimitives.ReadUInt32LittleEndian(hash.AsSpan(4)) % (uint)Animals.Length;
        return $"{Adjectives[adjective]} {Animals[animal]}";
    }

    /// <summary>The player's name, with a number after it if <paramref name="taken"/> already has that name.</summary>
    public static string For(PlayerIdentity player, IReadOnlyCollection<string> taken)
    {
        var name = For(player);
        var unique = name;
        for (var number = 2; taken.Contains(unique); number++)
        {
            unique = $"{name} {number}";
        }

        return unique;
    }
}
