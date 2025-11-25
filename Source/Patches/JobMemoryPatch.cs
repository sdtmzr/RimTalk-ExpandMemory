using System.Reflection;
using HarmonyLib;
using RimTalk.Memory;
using RimTalk.MemoryPatch;
using RimWorld;
using Verse;
using Verse.AI;

namespace RimTalk.Patches
{
    /// <summary>
    /// Patch to capture job start as memories
    /// </summary>
    [HarmonyPatch(typeof(Pawn_JobTracker), "StartJob")]
    public static class JobStartMemoryPatch
    {
        private static readonly FieldInfo pawnField = AccessTools.Field(
            typeof(Pawn_JobTracker),
            "pawn"
        );

        [HarmonyPostfix]
        public static void Postfix(Pawn_JobTracker __instance, Job newJob)
        {
            Pawn pawn = pawnField?.GetValue(__instance) as Pawn;
            if (pawn == null || !pawn.IsColonist || newJob == null || newJob.def == null)
                return;

            var memoryComp = pawn.TryGetComp<PawnMemoryComp>();
            if (memoryComp == null)
                return;

            // Check if action memory is enabled
            if (!RimTalkMemoryPatchMod.Settings.enableActionMemory)
                return;

            // === Work session aggregation ===
            // Let the aggregator handle this Job first
            WorkSessionAggregator.OnJobStarted(pawn, newJob.def, newJob.targetA.Thing);

            // If this Job is being tracked by the aggregator, skip single recording
            // Avoid generating duplicate "Haul - Wood" memories
            if (WorkSessionAggregator.IsJobBeingAggregated(newJob.def))
            {
                return; // Skip, let the aggregator handle it
            }

            // Skip insignificant jobs (Bug 4: ignore wandering and standing)
            if (!IsSignificantJob(newJob.def))
                return;

            // Build memory content
            string content = newJob.def.reportString;

            // Fix Bug 2: Only add target info if it's meaningful and not "TargetA"
            if (newJob.targetA.HasThing && newJob.targetA.Thing != pawn)
            {
                Thing targetThing = newJob.targetA.Thing;
                string targetName = "";

                // Try to get a meaningful name
                if (targetThing is Blueprint blueprint)
                {
                    targetName = blueprint.def.entityDefToBuild?.label ?? "";
                }
                else if (targetThing is Frame frame)
                {
                    targetName = frame.def.entityDefToBuild?.label ?? "";
                }
                else
                {
                    targetName = targetThing.LabelShort ?? targetThing.def?.label ?? "";
                }

                // Use regular expressions to filter meaningless target names
                if (!string.IsNullOrEmpty(targetName) && IsValidTargetName(targetName))
                {
                    content = content + " - " + targetName;
                }
            }

            float importance = GetJobImportance(newJob.def);
            memoryComp.AddMemory(content, MemoryType.Action, importance);
        }

        /// <summary>
        /// Checks if the target name is valid (filters out meaningless names like TargetA)
        /// </summary>
        private static bool IsValidTargetName(string targetName)
        {
            if (string.IsNullOrEmpty(targetName))
                return false;

            // Use regular expressions to filter:
            // 1. Target[A-Z] format (TargetA, TargetB, TargetC)
            if (
                System.Text.RegularExpressions.Regex.IsMatch(
                    targetName,
                    @"^Target[A-Z]$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase
                )
            )
                return false;

            // 2. Anything starting with Target (Target, TargetInfo, TargetCustom, etc.)
            if (
                System.Text.RegularExpressions.Regex.IsMatch(
                    targetName,
                    @"^Target\w*$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase
                )
            )
                return false;

            // 3. Purely numeric names
            if (System.Text.RegularExpressions.Regex.IsMatch(targetName, @"^\d+$"))
                return false;

            // 4. Only spaces or special characters
            if (System.Text.RegularExpressions.Regex.IsMatch(targetName, @"^[\s\W]+$"))
                return false;

            return true;
        }

        private static bool IsSignificantJob(JobDef jobDef)
        {
            // Skip trivial jobs (Bug 4)
            if (jobDef == JobDefOf.Goto)
                return false;
            if (jobDef == JobDefOf.Wait)
                return false;
            if (jobDef == JobDefOf.Wait_Downed)
                return false;
            if (jobDef == JobDefOf.Wait_Combat)
                return false;
            if (jobDef == JobDefOf.GotoWander)
                return false;
            if (jobDef == JobDefOf.Wait_Wander)
                return false;

            // Only filter wandering jobs, not all jobs containing "Wander"
            if (jobDef.defName == "GotoWander")
                return false;
            if (jobDef.defName == "Wait_Wander")
                return false;

            // Only filter standing/waiting jobs, not working jobs
            if (jobDef.defName == "Wait_Stand")
                return false;
            if (jobDef.defName == "Wait_SafeTemperature")
                return false;
            if (jobDef.defName == "Wait_MaintainPosture")
                return false;

            return true;
        }

        private static float GetJobImportance(JobDef jobDef)
        {
            // Combat and social jobs are more important
            if (jobDef == JobDefOf.AttackMelee)
                return 0.9f;
            if (jobDef == JobDefOf.AttackStatic)
                return 0.9f;
            if (jobDef == JobDefOf.SocialFight)
                return 0.85f;
            if (jobDef == JobDefOf.MarryAdjacentPawn)
                return 1.0f;
            if (jobDef == JobDefOf.SpectateCeremony)
                return 0.7f;
            if (jobDef == JobDefOf.Lovin)
                return 0.95f;

            // Work jobs are moderate importance
            return 0.5f;
        }
    }
}
