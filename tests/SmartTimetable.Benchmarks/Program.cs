using System.Diagnostics;
using System.Globalization;
using SmartTimetable.Scheduling.Solver;
using SmartTimetable.Scheduling.Validation;
using SmartTimetable.SchedulingTests.Data;

// Measures how long the solver needs for generated schools and how much memory it uses.
// Usage: dotnet run -c Release --project tests/SmartTimetable.Benchmarks -- [workers]
// Every school runs in a new process, one after another, so the measurements do not mix.

int[] classCounts = [40, 60, 80];
const int seeds = 5;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

if (args is ["school", var classCount, var seed, var workerCount])
{
    return MeasureSchool(int.Parse(classCount), int.Parse(seed), int.Parse(workerCount));
}

var workers = args.Length > 0 ? int.Parse(args[0]) : 4;
Console.WriteLine($"{Environment.ProcessorCount} logical processors, {workers} solver workers");
Console.WriteLine();
Console.WriteLine("| Classes | Seed | Lessons | Status | Violations | Seconds | Peak memory (MB) |");
Console.WriteLine("|---:|---:|---:|---|---:|---:|---:|");

var failures = 0;
foreach (var classes in classCounts)
{
    for (var number = 1; number <= seeds; number++)
    {
        using var process = Process.Start(
            Environment.ProcessPath!, ["school", $"{classes}", $"{number}", $"{workers}"]);
        process.WaitForExit();
        failures += process.ExitCode == 0 ? 0 : 1;
    }
}

Console.WriteLine();
Console.WriteLine(failures == 0 ? "Every school got a valid timetable." : $"{failures} schools failed.");
return failures == 0 ? 0 : 1;

static int MeasureSchool(int classCount, int seed, int workers)
{
    var input = SchoolGenerator.Create(classCount, seed);

    // Includes building the model and choosing rooms, not only the search
    var watch = Stopwatch.StartNew();
    var result = new TimetableSolver().Solve(
        input, new SolverOptions(TimeSpan.FromMinutes(2), workers, seed));
    watch.Stop();

    // Private memory, because the working set shrinks when the computer is short of memory
    using var process = Process.GetCurrentProcess();
    var peakMemory = process.PeakPagedMemorySize64 / (1024 * 1024);

    var violations = TimetableValidator.Validate(input, result.Lessons).Count;
    Console.WriteLine(
        $"| {classCount} | {seed} | {result.Lessons.Count} | {result.Status} | {violations} "
        + $"| {watch.Elapsed.TotalSeconds:0.0} | {peakMemory} |");
    return violations == 0 ? 0 : 1;
}
