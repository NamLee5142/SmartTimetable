namespace SmartTimetable.Scheduling.Solver;

/// <param name="TimeLimit">The solver stops after this time and returns the best timetable found.</param>
/// <param name="Workers">Number of parallel searches. More workers use more processor cores.</param>
/// <param name="RandomSeed">Stored with each run. With several workers it does not guarantee equal results.</param>
public sealed record SolverOptions(TimeSpan TimeLimit, int Workers, int RandomSeed);
