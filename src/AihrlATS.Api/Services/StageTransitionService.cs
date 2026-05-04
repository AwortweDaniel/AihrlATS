namespace AihrlATS.Api.Services;

public interface IStageTransitionService
{
    bool IsValidTransition(string fromStage, string toStage);
    bool IsTerminal(string stage);
}

public class StageTransitionService : IStageTransitionService
{
    // Pipeline rules:
    // applied    -> screening, rejected
    // screening  -> interview, rejected
    // interview  -> offer,     rejected
    // offer      -> hired,     rejected
    // hired      -> (terminal)
    // rejected   -> (terminal)

    private static readonly Dictionary<string, string[]> AllowedTransitions = new()
    {
        ["applied"]   = ["screening", "rejected"],
        ["screening"] = ["interview", "rejected"],
        ["interview"] = ["offer",     "rejected"],
        ["offer"]     = ["hired",     "rejected"],
        ["hired"]     = [],
        ["rejected"]  = []
    };

    public bool IsValidTransition(string fromStage, string toStage)
    {
        if (!AllowedTransitions.TryGetValue(fromStage, out var allowed))
            return false;

        return allowed.Contains(toStage);
    }

    public bool IsTerminal(string stage) =>
        stage is "hired" or "rejected";
}
