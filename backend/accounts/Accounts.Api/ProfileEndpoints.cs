using System.ComponentModel.DataAnnotations;
using StackAttack.Accounts.Client;

namespace StackAttack.Accounts.Api;

public static class ProfileEndpoints
{
    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Batch lookup other services and the web app use to turn uids into names and avatars.
        // Stub: no database yet, so it finds nobody. Stage 3 reads profiles from Postgres.
        endpoints.MapGet("/profiles", GetProfiles)
            .WithName("GetProfiles")
            .WithSummary("Look up profiles by uid")
            .WithDescription("Returns the profiles of the given uids. Unknown uids are left out.")
            .WithTags("Profiles")
            .ProducesValidationProblem();

        return endpoints;
    }

    // [MaxLength] is checked by AddValidation() before the handler runs; a longer list gets a 400
    // validation problem response.
    private static ProfileSummary[] GetProfiles(
        [MaxLength(ProfileLookup.MaxIds)] string[] ids) => [];
}
