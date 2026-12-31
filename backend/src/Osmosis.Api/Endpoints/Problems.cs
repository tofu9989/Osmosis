using Microsoft.AspNetCore.Http.HttpResults;

namespace Osmosis.Api.Endpoints;

internal static class Problems
{
    public static ProblemHttpResult Conflict(string title) =>
        TypedResults.Problem(title: title, statusCode: StatusCodes.Status409Conflict);

    public static ProblemHttpResult EmailNotConfigured() =>
        Conflict("Email is not set up on the server, so invites cannot be sent.");

    public static ProblemHttpResult ExceedsOwnPermissions() => TypedResults.Problem(
        title: "This requires permissions you do not have.", statusCode: StatusCodes.Status403Forbidden);

    public static ValidationProblem Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
