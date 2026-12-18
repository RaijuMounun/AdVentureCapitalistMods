using System.Collections.Generic;
using System.Linq;

namespace AC.Logic
{
    /// <summary>Spec 007 part A: which finished event task (TaskBasedEventService) to claim next.</summary>
    public static class TaskClaims
    {
        public sealed class Task
        {
            public Task(string id, bool done, bool failed)
            {
                Id = id;
                Done = done;
                Failed = failed;
            }

            public string Id { get; }

            /// <summary>Progress reached the goal (the game's own test in ClaimTask).</summary>
            public bool Done { get; }

            /// <summary>An expired golden task: no points, the game removes it itself.</summary>
            public bool Failed { get; }
        }

        /// <summary>
        /// The captured task service belongs to the planet that was active when the game created it. After a switch
        /// to another event it is stale until that event's own service is created (PR 21 review).
        /// </summary>
        public static bool ServiceIsCurrent(string? capturedFor, string? activePlanet) =>
            capturedFor != null && capturedFor == activePlanet;

        /// <summary>The first finished task that did not fail, or null. One per tick: a claim draws a new task.</summary>
        public static string? Pick(IReadOnlyList<Task> tasks) => tasks.FirstOrDefault(t => t.Done && !t.Failed)?.Id;

        public static string Status(IReadOnlyList<Task> tasks)
        {
            int claimable = tasks.Count(t => t.Done && !t.Failed);
            return claimable > 0
                ? $"event tasks: {claimable} to claim"
                : $"event tasks: nothing to claim ({tasks.Count(t => !t.Done)} in progress)";
        }
    }
}
