using AihrlATS.Api.Services;
using Xunit;

namespace AihrlATS.Tests;

/// <summary>
/// Unit tests for stage transition rules — no DB needed.
/// </summary>
public class StageTransitionTests
{
    private readonly IStageTransitionService _svc = new StageTransitionService();

    // ── Valid transitions ────────────────────────────────────────────────────

    [Theory]
    [InlineData("applied",   "screening")]
    [InlineData("applied",   "rejected")]
    [InlineData("screening", "interview")]
    [InlineData("screening", "rejected")]
    [InlineData("interview", "offer")]
    [InlineData("interview", "rejected")]
    [InlineData("offer",     "hired")]
    [InlineData("offer",     "rejected")]
    public void ValidTransitions_ShouldReturnTrue(string from, string to)
    {
        Assert.True(_svc.IsValidTransition(from, to));
    }

    // ── Invalid transitions ──────────────────────────────────────────────────

    [Theory]
    [InlineData("applied",   "hired")]      // skip multiple stages
    [InlineData("applied",   "offer")]
    [InlineData("hired",     "rejected")]   // terminal → anything
    [InlineData("rejected",  "screening")]  // terminal → anything
    [InlineData("offer",     "applied")]    // backwards
    [InlineData("interview", "applied")]    // backwards
    [InlineData("screening", "bogus")]      // unknown stage
    public void InvalidTransitions_ShouldReturnFalse(string from, string to)
    {
        Assert.False(_svc.IsValidTransition(from, to));
    }

    // ── Terminal stages ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("hired")]
    [InlineData("rejected")]
    public void TerminalStages_ShouldBeTerminal(string stage)
    {
        Assert.True(_svc.IsTerminal(stage));
    }

    [Theory]
    [InlineData("applied")]
    [InlineData("screening")]
    [InlineData("interview")]
    [InlineData("offer")]
    public void NonTerminalStages_ShouldNotBeTerminal(string stage)
    {
        Assert.False(_svc.IsTerminal(stage));
    }
}
