namespace StackAttack.Accounts.Client;

/// <summary>Limits of <c>GET /profiles?ids=</c>, shared by the endpoint and its callers.</summary>
public static class ProfileLookup
{
    /// <summary>Most uids one request may ask for; a longer list is answered with 400.</summary>
    public const int MaxIds = 100;
}
