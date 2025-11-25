using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Verse;
using RimWorld;

namespace RimTalk.Memory
{
    /// <summary>
    /// Work Session Aggregator - Aggregates frequent Job events into meaningful work memories
    /// Example: "Haul-Wood" repeated 50 times → "Spent 4 hours continuously hauling wood 50 times"
    /// </summary>
    public static class WorkSessionAggregator
    {
        // Currently tracked work sessions (one per Pawn)
        private static Dictionary<Pawn, CurrentWorkSession> activeSessions = new Dictionary<Pawn, CurrentWorkSession>();
        
        // Configuration parameters
        private const int SESSION_TIMEOUT_TICKS = 2500; // End session after about 1 hour of inactivity
        private const int MIN_SESSION_DURATION = 300;   // Minimum session duration (about 12 seconds)
        private const int MIN_COUNT_FOR_AGGREGATION = 3; // Aggregate only if repeated at least 3 times
        
        /// <summary>
        /// Handles Job start event
        /// </summary>
        public static void OnJobStarted(Pawn pawn, JobDef jobDef, Thing target)
        {
            if (pawn == null || jobDef == null) return;
            if (!ShouldTrackJob(jobDef)) return;
            
            // Get target info
            string genericTargetName = GetGenericTargetName(target);
            ThingDef targetDef = target?.def;
            
            // Check for active session
            if (activeSessions.TryGetValue(pawn, out var session))
            {
                // Check if same type of work
                if (IsSameWorkType(session, jobDef, genericTargetName))
                {
                    // Continue current session, update stats
                    session.count++;
                    session.lastActivityTick = Find.TickManager.TicksGame;
                    
                    // Add new target to collection
                    if (targetDef != null && !session.processedItems.Contains(targetDef))
                    {
                        session.processedItems.Add(targetDef);
                    }
                    
                    // Add target label
                    if (!string.IsNullOrEmpty(genericTargetName) && !session.targetLabels.Contains(genericTargetName))
                    {
                        session.targetLabels.Add(genericTargetName);
                    }
                }
                else
                {
                    // Work type changed, end old session, start new session
                    FinalizeSession(pawn, session);
                    StartNewSession(pawn, jobDef, genericTargetName, target, targetDef);
                }
            }
            else
            {
                // No active session, start new session
                StartNewSession(pawn, jobDef, genericTargetName, target, targetDef);
            }
        }
        
        /// <summary>
        /// Periodically checks for session timeouts
        /// </summary>
        public static void CheckSessionTimeouts()
        {
            if (Find.TickManager == null) return;
            
            int currentTick = Find.TickManager.TicksGame;
            var expiredPawns = new List<Pawn>();
            
            foreach (var kvp in activeSessions)
            {
                var pawn = kvp.Key;
                var session = kvp.Value;
                
                // Check for timeout
                if (currentTick - session.lastActivityTick > SESSION_TIMEOUT_TICKS)
                {
                    FinalizeSession(pawn, session);
                    expiredPawns.Add(pawn);
                }
            }
            
            // Clean up expired sessions
            foreach (var pawn in expiredPawns)
            {
                activeSessions.Remove(pawn);
            }
        }
        
        /// <summary>
        /// Manually end session (e.g. Pawn dies or leaves map)
        /// </summary>
        public static void ForceEndSession(Pawn pawn)
        {
            if (activeSessions.TryGetValue(pawn, out var session))
            {
                FinalizeSession(pawn, session);
                activeSessions.Remove(pawn);
            }
        }
        
        private static void StartNewSession(Pawn pawn, JobDef jobDef, string targetName, Thing target, ThingDef targetDef)
        {
            var session = new CurrentWorkSession
            {
                pawn = pawn,
                jobDef = jobDef,
                genericTargetName = targetName,
                startTimeTick = Find.TickManager.TicksGame,
                lastActivityTick = Find.TickManager.TicksGame,
                count = 1,
                processedItems = new List<ThingDef>(),
                primaryTargetDef = targetDef,
                targetLabels = new List<string>()
            };
            
            if (targetDef != null)
            {
                session.processedItems.Add(targetDef);
            }
            
            if (!string.IsNullOrEmpty(targetName))
            {
                session.targetLabels.Add(targetName);
            }
            
            activeSessions[pawn] = session;
        }
        
        private static void FinalizeSession(Pawn pawn, CurrentWorkSession session)
        {
            if (Find.TickManager == null) return;
            
            // Check if aggregation conditions are met
            int duration = Find.TickManager.TicksGame - session.startTimeTick;
            
            if (duration < MIN_SESSION_DURATION || session.count < MIN_COUNT_FOR_AGGREGATION)
            {
                // Too short or too few, not worth recording
                return;
            }
            
            // Generate aggregated text
            string aggregatedText = GenerateAggregatedText(session, duration);
            
            // Pass to existing memory system
            var memoryComp = pawn.TryGetComp<FourLayerMemoryComp>();
            if (memoryComp != null)
            {
                // Use medium importance, since it's aggregated work memory
                float importance = CalculateImportance(session, duration);
                memoryComp.AddActiveMemory(aggregatedText, MemoryType.Action, importance);
                
                if (Prefs.DevMode)
                {
                    Log.Message($"[WorkSession] {pawn.LabelShort}: {aggregatedText} (importance: {importance:F2})");
                }
            }
        }
        
        private static string GenerateAggregatedText(CurrentWorkSession session, int durationTicks)
        {
            var sb = new StringBuilder();
            
            // Duration description
            string durationDesc = GetDurationDescription(durationTicks);
            
            // Job type description
            string jobDesc = GetJobDescription(session.jobDef);
            
            // Build target description
            string targetDesc = BuildTargetDescription(session);
            
            // Generate natural language text
            if (session.count >= 10)
            {
                // Many repetitions: "Spent 4 hours continuously hauling 50 times wood, steel"
                sb.Append($"Spent {durationDesc} continuously {jobDesc} {session.count} times");
                if (!string.IsNullOrEmpty(targetDesc))
                {
                    sb.Append($" {targetDesc}");
                }
            }
            else
            {
                // Few repetitions: "Hauled 5 times in 2 hours wood"
                sb.Append($"{durationDesc} {jobDesc} {session.count} times");
                if (!string.IsNullOrEmpty(targetDesc))
                {
                    sb.Append($" {targetDesc}");
                }
            }
            
            return sb.ToString();
        }
        
        /// <summary>
        /// Build target description (supports multiple targets)
        /// </summary>
        private static string BuildTargetDescription(CurrentWorkSession session)
        {
            if (session.targetLabels.Count == 0)
                return "";
            
            if (session.targetLabels.Count == 1)
            {
                // Single target: "wood"
                return session.targetLabels[0];
            }
            else if (session.targetLabels.Count <= 3)
            {
                // Few targets: "wood, steel, component"
                return string.Join(", ", session.targetLabels);
            }
            else
            {
                // Many targets: "wood, steel, component and 4 other items"
                var first3 = session.targetLabels.Take(3);
                return $"{string.Join(", ", first3)} and {session.targetLabels.Count} other items";
            }
        }
        
        private static float CalculateImportance(CurrentWorkSession session, int duration)
        {
            // Base importance: 0.4 (work memory is slightly less than single event 0.5)
            float importance = 0.4f;
            
            // Adjust by duration (longer work is more important)
            if (duration > 15000) // Over 10 hours
                importance += 0.2f;
            else if (duration > 7500) // Over 5 hours
                importance += 0.1f;
            
            // Adjust by repetition count
            if (session.count >= 20)
                importance += 0.15f;
            else if (session.count >= 10)
                importance += 0.1f;
            
            // Bonus for special work types
            if (IsHighPriorityJob(session.jobDef))
                importance += 0.1f;
            
            return Math.Min(importance, 0.8f); // Max 0.8
        }
        
        /// <summary>
        /// Determines if a Job type should be aggregated (instead of recorded individually)
        /// </summary>
        public static bool IsJobBeingAggregated(JobDef jobDef)
        {
            if (jobDef == null) return false;
            
            // Repeatable work types should be aggregated
            string defName = jobDef.defName;
            
            if (defName.Contains("Haul")) return true;      // Hauling
            if (defName.Contains("Construct")) return true; // Construction
            if (defName.Contains("Plant")) return true;     // Planting
            if (defName.Contains("Harvest")) return true;   // Harvesting
            if (defName.Contains("Mine")) return true;      // Mining
            if (defName.Contains("Clean")) return true;     // Cleaning
            if (defName.Contains("Cook")) return true;      // Cooking
            if (defName.Contains("Repair")) return true;    // Repairing
            
            // Other work types are recorded individually (e.g. research, treatment, etc.)
            return false;
        }
        
        private static bool ShouldTrackJob(JobDef jobDef)
        {
            if (jobDef == null) return false;
            
            // Filter out jobs not worth tracking
            if (jobDef == JobDefOf.Goto) return false;
            if (jobDef == JobDefOf.Wait) return false;
            if (jobDef == JobDefOf.Wait_Downed) return false;
            if (jobDef == JobDefOf.GotoWander) return false;
            
            string defName = jobDef.defName;
            if (defName.Contains("Wait")) return false;
            
            // Combat and social jobs are not aggregated (already handled with high importance)
            if (jobDef == JobDefOf.AttackMelee) return false;
            if (jobDef == JobDefOf.AttackStatic) return false;
            if (jobDef == JobDefOf.SocialFight) return false;
            if (jobDef == JobDefOf.MarryAdjacentPawn) return false;
            if (jobDef == JobDefOf.Lovin) return false;
            
            return true;
        }
        
        private static bool IsSameWorkType(CurrentWorkSession session, JobDef newJobDef, string newTargetName)
        {
            // Job type must be the same
            if (session.jobDef != newJobDef)
                return false;
            
            // If generic job (no specific target), consider same
            if (string.IsNullOrEmpty(session.genericTargetName) && string.IsNullOrEmpty(newTargetName))
                return true;
            
            // Both have target names, consider same type of work
            if (!string.IsNullOrEmpty(session.genericTargetName) || !string.IsNullOrEmpty(newTargetName))
                return true;
            
            return true;
        }
        
        private static string GetGenericTargetName(Thing target)
        {
            if (target == null) return "";
            
            // For buildings: use blueprint's target
            if (target is Blueprint blueprint)
            {
                return blueprint.def.entityDefToBuild?.label ?? "";
            }
            
            if (target is Frame frame)
            {
                return frame.def.entityDefToBuild?.label ?? "";
            }
            
            // Get label
            string label = target.def?.label ?? "";
            
            // Use regex to filter meaningless names
            if (string.IsNullOrEmpty(label))
                return "";
            
            // Regex: match Target[A-Z], starts with Target, or pure numbers
            if (System.Text.RegularExpressions.Regex.IsMatch(label, @"^Target[A-Z]?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                return "";
            
            if (System.Text.RegularExpressions.Regex.IsMatch(label, @"^Target\w*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                return "";
            
            if (System.Text.RegularExpressions.Regex.IsMatch(label, @"^\d+$"))
                return "";
            
            return label;
        }
        
        private static string GetDurationDescription(int ticks)
        {
            float hours = ticks / 2500f;
            
            if (hours < 1f) return "less than 1 hour";
            if (hours < 2f) return "about 1 hour";
            if (hours < 4f) return "about 2-3 hours";
            if (hours < 8f) return "about half a day";
            if (hours < 16f) return "about most of the day";
            return "all day";
        }
        
        private static string GetJobDescription(JobDef jobDef)
        {
            if (jobDef == null) return "work";
            
            // Special handling for common jobs
            string defName = jobDef.defName;
            
            if (defName.Contains("Construct")) return "constructing";
            if (defName.Contains("Cook")) return "cooking";
            if (defName.Contains("Plant")) return "planting";
            if (defName.Contains("Harvest")) return "harvesting";
            if (defName.Contains("Mine")) return "mining";
            if (defName.Contains("Haul")) return "hauling";
            if (defName.Contains("Clean")) return "cleaning";
            if (defName.Contains("Research")) return "researching";
            if (defName.Contains("Doctor")) return "treating";
            if (defName.Contains("Repair")) return "repairing";
            
            // Use Job's reportString as default description
            return jobDef.reportString ?? jobDef.defName;
        }
        
        private static bool IsHighPriorityJob(JobDef jobDef)
        {
            if (jobDef == null) return false;
            
            // Important jobs: research, medical, construction
            string defName = jobDef.defName;
            
            if (defName.Contains("Research")) return true;
            if (defName.Contains("Doctor")) return true;
            if (defName.Contains("Tend")) return true;
            if (defName.Contains("Construct")) return true;
            
            return false;
        }
        
        /// <summary>
        /// Current work session state
        /// </summary>
        private class CurrentWorkSession
        {
            public Pawn pawn;
            public JobDef jobDef;
            public string genericTargetName;      // Reserved for single target cases
            public int startTimeTick;
            public int lastActivityTick;
            public int count;
            public List<ThingDef> processedItems; // All processed item types
            public ThingDef primaryTargetDef;     // Main target type (used to determine if session should end)
            public List<string> targetLabels;     // All collected target labels
        }
    }
}
