using Google.OrTools.Sat;

namespace SmartTimetable.Scheduling.Solver;

internal static class CpModelExtensions
{
    /// <summary>Makes the model infeasible, for input that contradicts a mandatory rule.</summary>
    public static void AddImpossible(this CpModel model) => model.AddBoolOr([]);
}
