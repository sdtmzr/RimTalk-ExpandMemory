using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Verse;
using RimWorld;

namespace RimTalk.Memory
{
    /// <summary>
    /// Dynamic Memory Injection System - Tavern-like smart injection
    /// Based on time decay, importance, and keyword match dynamic scoring
    /// </summary>
    public static class DynamicMemoryInjection
    {
        /// <summary>
        /// Weight Config
        /// </summary>
        public static class Weights
        {
            public static float TimeDecay = 0.3f;        // Time decay weight
            public static float Importance = 0.3f;       // Importance weight
            public static float KeywordMatch = 0.4f;     // Keyword match weight
            public static float LayerBonus = 0.2f;       // Layer bonus (ABM > SCM > ELS > CLPA)
            public static float PinnedBonus = 0.5f;      // Pinned memory bonus
            public static float UserEditedBonus = 0.3f;  // User edited bonus
        }

        /// <summary>
        /// Dynamically inject memories into dialog prompt
        /// </summary>
        /// <param name="pawn">Target pawn</param>
        /// <param name="context">Dialog context (for keyword extraction)</param>
        /// <param name="maxMemories">Max injected memories</param>
        /// <returns>Formatted memory prompt text</returns>
        public static string InjectMemories(Pawn pawn, string context, int maxMemories = 10)
        {
            return InjectMemoriesWithDetails(pawn.TryGetComp<FourLayerMemoryComp>(), context, maxMemories, out _);
        }

        /// <summary>
        /// Dynamically inject memories (with detailed score info) - for preview
        /// </summary>
        public static string InjectMemoriesWithDetails(
            FourLayerMemoryComp memoryComp, 
            string context, 
            int maxMemories,
            out List<MemoryScore> scores)
        {
            scores = new List<MemoryScore>();

            if (memoryComp == null)
                return string.Empty;

            // Extract context keywords
            List<string> contextKeywords = ExtractKeywords(context);

            // Collect memories: skip ultra-short-term (ABM), only collect SCM, ELS, CLPA
            var allMemories = new List<MemoryEntry>();
            // allMemories.AddRange(memoryComp.ActiveMemories); // No longer inject ultra-short-term
            allMemories.AddRange(memoryComp.SituationalMemories);
            allMemories.AddRange(memoryComp.EventLogMemories);
            
            // If context clearly needs, also include archive memories
            if (ShouldIncludeArchive(context))
            {
                allMemories.AddRange(memoryComp.ArchiveMemories.Take(20));
            }

            if (allMemories.Count == 0)
                return string.Empty;

            // Get threshold setting
            float threshold = RimTalk.MemoryPatch.RimTalkMemoryPatchMod.Settings?.memoryScoreThreshold ?? 0.15f;

            // Score each memory and filter low scores
            var scoredMemories = allMemories
                .Select(m => new ScoredMemory
                {
                    Memory = m,
                    Score = CalculateMemoryScore(m, contextKeywords, false) // Do not apply time bonus for SCM/ELS
                })
                .Where(sm => sm.Score >= threshold) // Apply threshold filter
                .OrderByDescending(sm => sm.Score)
                .Take(maxMemories)
                .ToList();

            // If no memory meets threshold, return null
            if (scoredMemories.Count == 0)
            {
                if (Prefs.DevMode)
                {
                    Log.Message($"[Memory Injection] No memories met threshold ({threshold:F2}), returning null");
                }
                return null;
            }

            // Generate detailed score info
            foreach (var scored in scoredMemories)
            {
                float timeScore = 0f; // SCM and ELS do not calculate time score
                float importanceScore = scored.Memory.importance * Weights.Importance;
                float keywordScore = CalculateKeywordMatchScore(scored.Memory, contextKeywords) * Weights.KeywordMatch;
                float bonusScore = GetLayerBonus(scored.Memory.layer) * Weights.LayerBonus;
                if (scored.Memory.isPinned) bonusScore += Weights.PinnedBonus;
                if (scored.Memory.isUserEdited) bonusScore += Weights.UserEditedBonus;

                scores.Add(new MemoryScore
                {
                    Memory = scored.Memory,
                    TotalScore = scored.Score,
                    TimeScore = timeScore,
                    ImportanceScore = importanceScore,
                    KeywordScore = keywordScore,
                    BonusScore = bonusScore
                });
            }

            // Build injection text
            return FormatMemoriesForInjection(scoredMemories);
        }

        /// <summary>
        /// Calculate memory score
        /// </summary>
        private static float CalculateMemoryScore(MemoryEntry memory, List<string> contextKeywords, bool includeTimeDecay = true)
        {
            float score = 0f;

            // 1. Time decay score - only for CLPA, not for ABM and SCM
            if (includeTimeDecay && memory.layer == MemoryLayer.Archive)
            {
                int currentTick = Find.TickManager.TicksGame;
                int age = currentTick - memory.timestamp;
                float timeScore = UnityEngine.Mathf.Exp(-age / 60000f);
                score += timeScore * Weights.TimeDecay;
            }

            // 2. Importance score
            score += memory.importance * Weights.Importance;

            // 3. Keyword match score
            float keywordScore = CalculateKeywordMatchScore(memory, contextKeywords);
            score += keywordScore * Weights.KeywordMatch;

            // 4. Layer bonus (more active layers get higher bonus)
            float layerBonus = GetLayerBonus(memory.layer);
            score += layerBonus * Weights.LayerBonus;

            // 5. Special bonus
            if (memory.isPinned)
                score += Weights.PinnedBonus;
            
            if (memory.isUserEdited)
                score += Weights.UserEditedBonus;

            // 6. Activity bonus
            score += memory.activity * 0.1f;

            return score;
        }

        /// <summary>
        /// Calculate time decay score
        /// </summary>
        private static float CalculateTimeDecayScore(MemoryEntry memory)
        {
            int currentTick = Find.TickManager.TicksGame;
            int age = currentTick - memory.timestamp;

            // Use exponential decay
            // Half-life set to 1 day (60000 ticks)
            return UnityEngine.Mathf.Exp(-age / 60000f);
        }

        /// <summary>
        /// Calculate keyword match score
        /// </summary>
        private static float CalculateKeywordMatchScore(MemoryEntry memory, List<string> contextKeywords)
        {
            if (contextKeywords == null || contextKeywords.Count == 0)
                return 0f;

            if (memory.keywords == null || memory.keywords.Count == 0)
                return 0f;

            // Use Jaccard similarity
            var intersection = memory.keywords.Intersect(contextKeywords).Count();
            var union = memory.keywords.Union(contextKeywords).Count();

            if (union == 0)
                return 0f;

            float jaccardSimilarity = (float)intersection / union;

            // Also consider direct content match
            float contentMatch = 0f;
            foreach (var keyword in contextKeywords)
            {
                if (memory.content.Contains(keyword))
                    contentMatch += 0.2f;
            }

            return UnityEngine.Mathf.Min(jaccardSimilarity + contentMatch, 1f);
        }

        /// <summary>
        /// Get layer bonus
        /// </summary>
        private static float GetLayerBonus(MemoryLayer layer)
        {
            switch (layer)
            {
                case MemoryLayer.Active:
                    return 1.0f;
                case MemoryLayer.Situational:
                    return 0.7f;
                case MemoryLayer.EventLog:
                    return 0.4f;
                case MemoryLayer.Archive:
                    return 0.2f;
                default:
                    return 0f;
            }
        }

        /// <summary>
        /// Determine whether to include archive memories
        /// </summary>
        private static bool ShouldIncludeArchive(string context)
        {
            if (string.IsNullOrEmpty(context))
                return false;

            // Detect if past/history keywords are mentioned
            string[] archiveKeywords = { "past", "before", "once", "remember", "recall", "history", "at that time", "then" };
            
            foreach (var keyword in archiveKeywords)
            {
                if (context.Contains(keyword))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Extract context keywords (simple Chinese word segmentation)
        /// </summary>
        private static List<string> ExtractKeywords(string text)
        {
            if (string.IsNullOrEmpty(text))
                return new List<string>();

            var keywords = new HashSet<string>();

            // Simple Chinese keyword extraction (2-4 character words)
            for (int length = 2; length <= 4; length++)
            {
                for (int i = 0; i <= text.Length - length; i++)
                {
                    string word = text.Substring(i, length);
                    
                    // Filter out pure symbols and whitespace
                    if (word.Any(c => char.IsLetterOrDigit(c)))
                    {
                        keywords.Add(word);
                    }
                }
            }

            // Limit keyword count
            return keywords.Take(20).ToList();
        }

        /// <summary>
        /// Format memories for injection into System Rule
        /// </summary>
        private static string FormatMemoriesForInjection(List<ScoredMemory> scoredMemories)
        {
            if (scoredMemories == null || scoredMemories.Count == 0)
                return string.Empty;

            var sb = new StringBuilder();

            // Group by layer, but use more concise format
            var byLayer = scoredMemories.GroupBy(sm => sm.Memory.layer);

            int index = 1;
            foreach (var group in byLayer.OrderBy(g => g.Key))
            {
                foreach (var scored in group)
                {
                    var memory = scored.Memory;
                    
                    // Concise format, suitable for system rule
                    string typeTag = GetMemoryTypeTag(memory.type);
                    string timeStr = memory.TimeAgoString;
                    
                    sb.AppendLine($"{index}. [{typeTag}] {memory.content} ({timeStr})");
                    index++;
                }
            }

            return sb.ToString();
        }
        
        /// <summary>
        /// Get memory type tag
        /// </summary>
        private static string GetMemoryTypeTag(MemoryType type)
        {
            switch (type)
            {
                case MemoryType.Conversation:
                    return "Conversation";
                case MemoryType.Action:
                    return "Action";
                case MemoryType.Observation:
                    return "Observation";
                case MemoryType.Event:
                    return "Event";
                case MemoryType.Emotion:
                    return "Emotion";
                case MemoryType.Relationship:
                    return "Relationship";
                default:
                    return "Memory";
            }
        }

        /// <summary>
        /// Scored memory
        /// </summary>
        private class ScoredMemory
        {
            public MemoryEntry Memory;
            public float Score;
        }

        /// <summary>
        /// Memory score details
        /// </summary>
        public class MemoryScore
        {
            public MemoryEntry Memory;
            public float TotalScore;
            public float TimeScore;
            public float ImportanceScore;
            public float KeywordScore;
            public float BonusScore;
        }
    }
}
