using System.Globalization;
using Google.OrTools.Sat;
using SmartTimetable.Scheduling.Input;

namespace SmartTimetable.Scheduling.Solver;

/// <summary>Searches for a timetable that satisfies every mandatory rule. Never weakens a rule.</summary>
public sealed class TimetableSolver
{
    public SolverResult Solve(
        SchedulingInput input,
        SolverOptions options,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var timetable = new TimetableModel(input);
        var solver = new CpSolver { StringParameters = Parameters(options) };

        using var stopOnCancel = cancellationToken.Register(solver.StopSearch);
        var status = Translate(solver.Solve(timetable.Model));
        cancellationToken.ThrowIfCancellationRequested();

        return new SolverResult(
            status,
            status is SolverStatus.Optimal or SolverStatus.Feasible ? timetable.ReadLessons(solver) : [],
            TimeSpan.FromSeconds(solver.WallTime()));
    }

    private static string Parameters(SolverOptions options) => string.Create(
        CultureInfo.InvariantCulture,
        $"max_time_in_seconds:{options.TimeLimit.TotalSeconds:0.###} num_workers:{options.Workers} random_seed:{options.RandomSeed}");

    private static SolverStatus Translate(CpSolverStatus status) => status switch
    {
        CpSolverStatus.Optimal => SolverStatus.Optimal,
        CpSolverStatus.Feasible => SolverStatus.Feasible,
        CpSolverStatus.Infeasible => SolverStatus.Infeasible,
        CpSolverStatus.ModelInvalid => SolverStatus.ModelInvalid,
        _ => SolverStatus.Unknown,
    };
}
