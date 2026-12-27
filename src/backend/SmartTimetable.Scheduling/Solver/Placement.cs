using Google.OrTools.Sat;
using SmartTimetable.Scheduling.Input;

namespace SmartTimetable.Scheduling.Solver;

/// <summary>A possible lesson: <paramref name="IsUsed"/> decides whether it takes place.</summary>
internal sealed record Placement(AssignmentInput Assignment, SlotInput Slot, BoolVar IsUsed);
