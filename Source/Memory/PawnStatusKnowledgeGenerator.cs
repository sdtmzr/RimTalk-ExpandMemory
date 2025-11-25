using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using RimWorld;

namespace RimTalk.Memory
{
    /// <summary>
    /// Generates Pawn Status Knowledge for new/old members
    /// </summary>
    public static class PawnStatusKnowledgeGenerator
    {
        /// <summary>
        /// Updates status knowledge for all colonists
        /// Called periodically to update status for all pawns
        /// </summary>
        public static void UpdateAllColonistStatus()
        {
            var library = MemoryManager.GetCommonKnowledge();
            if (library == null) return;

            int currentTick = Find.TickManager.TicksGame;
            
            // HashSet to avoid duplicate pawns
            var processedNames = new HashSet<string>();

            foreach (var map in Find.Maps)
            {
                foreach (var pawn in map.mapPawns.FreeColonists)
                {
                    // Unique key for each pawn
                    string uniqueKey = $"{pawn.LabelShort}_{pawn.thingIDNumber}";
                    if (processedNames.Contains(uniqueKey))
                        continue;
                    
                    processedNames.Add(uniqueKey);
                    
                    try
                    {
                        UpdatePawnStatusKnowledge(pawn, library, currentTick);
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"[PawnStatus] Error updating status for {pawn.LabelShort}: {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// Updates status knowledge for a single pawn
        /// Called with pawn and library, uses unique ID
        /// </summary>
        public static void UpdatePawnStatusKnowledge(Pawn pawn, CommonKnowledgeLibrary library, int currentTick)
        {
            if (pawn == null || library == null) return;

            try
            {
                // Get the time the pawn joined the colony
                int joinTick = pawn.records.GetAsInt(RecordDefOf.TimeAsColonistOrColonyAnimal);
                int daysInColony = joinTick / GenDate.TicksPerDay;

                // Unique status tag for pawn
                string statusTag = $"{pawn.LabelShort},Status";
                var existingEntry = library.Entries.FirstOrDefault(e => e.tag == statusTag);

                string content = GenerateStatusContent(pawn, daysInColony);
                float importance = GetStatusImportance(daysInColony);

                if (existingEntry != null)
                {
                    // Update entry if content changed
                    if (existingEntry.content != content)
                    {
                        existingEntry.content = content;
                        existingEntry.importance = importance;
                        
                        if (Prefs.DevMode)
                        {
                            Log.Message($"[PawnStatus] Updated status for {pawn.LabelShort}: {content.Substring(0, Math.Min(50, content.Length))}...");
                        }
                    }
                }
                else
                {
                    // Create new entry
                    var newEntry = new CommonKnowledgeEntry(statusTag, content)
                    {
                        importance = importance,
                        isEnabled = true
                    };
                    
                    library.AddEntry(newEntry);
                    
                    if (Prefs.DevMode)
                    {
                        Log.Message($"[PawnStatus] Created status for {pawn.LabelShort}");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[PawnStatus] Failed to update status for {pawn?.LabelShort ?? "Unknown"}: {ex.Message}");
            }
        }

        /// <summary>
        /// Generates status content for pawn
        /// Called with pawn and days in colony, returns status string
        /// </summary>
        private static string GenerateStatusContent(Pawn pawn, int daysInColony)
        {
            string name = pawn.LabelShort;
            string race = pawn.def?.label ?? "Unknown Race";
            
            if (daysInColony < 1)
            {
                // Less than 1 day
                return $"{name}({race}) has just joined the colony, still adapting and unfamiliar with the environment.";
            }
            else if (daysInColony < 3)
            {
                // 1-3 days
                return $"{name}({race}) has been in the colony for {daysInColony} days, still new and learning the ropes.";
            }
            else if (daysInColony < 7)
            {
                // 3-7 days
                return $"{name}({race}) has been in the colony for {daysInColony} days, starting to settle in but not fully integrated yet.";
            }
            else if (daysInColony < 15)
            {
                // 1-2 weeks
                return $"{name}({race}) has been in the colony for {daysInColony} days, becoming familiar and building relationships.";
            }
            else if (daysInColony < 30)
            {
                // 2-4 weeks
                return $"{name}({race}) is a regular member of the colony for {daysInColony} days, actively participating and contributing.";
            }
            else if (daysInColony < 60)
            {
                // 1-2 months
                return $"{name}({race}) has been in the colony for {daysInColony} days, a veteran member with deep ties.";
            }
            else
            {
                // Over 2 months - senior member
                return $"{name}({race}) is a senior member of the colony for {daysInColony} days, highly respected and influential.";
            }
        }

        /// <summary>
        /// Gets importance based on days in colony
        /// </summary>
        private static float GetStatusImportance(int daysInColony)
        {
            if (daysInColony < 7)
            {
                // New member - high importance
                return 0.95f;
            }
            else if (daysInColony < 30)
            {
                // Regular member - medium importance
                return 0.80f;
            }
            else
            {
                // Senior member - lower importance
                return 0.60f;
            }
        }

        /// <summary>
        /// Cleans up status knowledge when pawn leaves or dies
        /// </summary>
        public static void CleanupPawnStatusKnowledge(Pawn pawn)
        {
            if (pawn == null) return;

            var library = MemoryManager.GetCommonKnowledge();
            if (library == null) return;

            string statusTag = $"{pawn.LabelShort},Status";
            var entry = library.Entries.FirstOrDefault(e => e.tag == statusTag);
            
            if (entry != null)
            {
                library.RemoveEntry(entry);
                
                if (Prefs.DevMode)
                {
                    Log.Message($"[PawnStatus] Removed status for {pawn.LabelShort}");
                }
            }
        }
    }
}
