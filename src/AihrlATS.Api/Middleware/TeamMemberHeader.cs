using AihrlATS.Api.Data;
using Microsoft.AspNetCore.Mvc;

namespace AihrlATS.Api.Middleware;

public static class TeamMemberHeader
{
    public const string HeaderName = "X-Team-Member-Id";

    public static async Task<(bool valid, Guid memberId, IActionResult? error)> ResolveAsync(
        HttpRequest request,
        AppDbContext db)
    {
        if (!request.Headers.TryGetValue(HeaderName, out var value) ||
            !Guid.TryParse(value, out var memberId))
        {
            return (false, Guid.Empty, new BadRequestObjectResult(new ProblemDetails
            {
                Title = "Missing or invalid X-Team-Member-Id header",
                Status = 400
            }));
        }

        var exists = await db.TeamMembers.FindAsync(memberId);
        if (exists is null)
        {
            return (false, Guid.Empty, new BadRequestObjectResult(new ProblemDetails
            {
                Title = "Team member not found",
                Detail = $"No team member with id {memberId}",
                Status = 400
            }));
        }

        return (true, memberId, null);
    }
}