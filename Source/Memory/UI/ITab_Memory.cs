using UnityEngine;
using Verse;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using RimTalk.MemoryPatch;

namespace RimTalk.Memory.UI
{
    /// <summary>
    /// Inspector tab for viewing pawn memories
    /// </summary>
    public class ITab_Memory : ITab
    {
        private Vector2 scrollPosition = Vector2.zero;
        private MemoryType? filterType = null;
        private bool showShortTerm = true; // Default: show short-term memory
        private bool showLongTerm = true;  // Default: show long-term memory

        public ITab_Memory()
        {
            size = new Vector2(500f, 600f);
            labelKey = "RimTalk_TabMemory";
            tutorTag = "RimTalkMemory";
        }

        protected override void FillTab()
        {
            // Get selected pawn
            Pawn pawn = Find.Selector.SingleSelectedThing as Pawn;
            if (pawn == null) return;

            var memoryComp = pawn.TryGetComp<PawnMemoryComp>();
            if (memoryComp == null) return;

            Rect rect = new Rect(0f, 0f, size.x, size.y).ContractedBy(10f);
            GUI.BeginGroup(rect);

            // Header
            Rect headerRect = new Rect(0f, 0f, rect.width, 40f);
            Text.Font = GameFont.Medium;
            Widgets.Label(headerRect, TranslatorFormattedStringExtensions.Translate("RimTalk_MemoryTitle", pawn.LabelShort));
            Text.Font = GameFont.Small;

            // Filter buttons
            Rect filterRect = new Rect(0f, 45f, rect.width, 30f);
            DrawFilterButtons(filterRect);

            // Memory type toggle buttons (Short-term/Long-term switch)
            Rect toggleRect = new Rect(0f, 80f, rect.width, 30f);
            DrawMemoryTypeToggles(toggleRect);

            // Memory stats
            Rect statsRect = new Rect(0f, 115f, rect.width, 40f);
            DrawMemoryStats(statsRect, memoryComp);

            // Memory list
            Rect listRect = new Rect(0f, 160f, rect.width, rect.height - 160f);
            DrawMemoryList(listRect, memoryComp);

            GUI.EndGroup();
        }

        private void DrawFilterButtons(Rect rect)
        {
            // Dynamic button count: 1 "All" + enum memory type buttons (exclude unimplemented Observation)
            var types = System.Enum.GetValues(typeof(MemoryType)).Cast<MemoryType>()
                .Where(t => t != MemoryType.Observation) // Filter unimplemented type
                .ToList();
            int totalButtons = types.Count + 1; // Include "All"
            float buttonWidth = rect.width / totalButtons;

            // All button
            Rect allRect = new Rect(rect.x, rect.y, buttonWidth, rect.height);
            if (Widgets.ButtonText(allRect, "RimTalk_Filter_All".Translate()))
            {
                filterType = null;
            }

            // Specific type buttons
            for (int i = 0; i < types.Count; i++)
            {
                MemoryType type = types[i];
                Rect buttonRect = new Rect(rect.x + buttonWidth * (i + 1), rect.y, buttonWidth, rect.height);
                string buttonLabel = ("RimTalk_Filter_" + type.ToString()).Translate();
                if (Widgets.ButtonText(buttonRect, buttonLabel))
                {
                    filterType = type;
                }
            }
        }

        private void DrawMemoryTypeToggles(Rect rect)
        {
            float buttonWidth = rect.width / 2f;
            
            // Short-term memory button
            Rect shortTermRect = new Rect(rect.x, rect.y, buttonWidth - 2f, rect.height);
            string shortTermLabel = "Short-term Memory" + (showShortTerm ? " ✓" : "");
            if (Widgets.ButtonText(shortTermRect, shortTermLabel))
            {
                bool newShowShortTerm = !showShortTerm;
                // Ensure at least one is selected
                if (!newShowShortTerm && !showLongTerm)
                {
                    showLongTerm = true;
                }
                showShortTerm = newShowShortTerm;
            }
            
            // Long-term memory button
            Rect longTermRect = new Rect(rect.x + buttonWidth + 2f, rect.y, buttonWidth - 2f, rect.height);
            string longTermLabel = "Long-term Memory" + (showLongTerm ? " ✓" : "");
            if (Widgets.ButtonText(longTermRect, longTermLabel))
            {
                bool newShowLongTerm = !showLongTerm;
                // Ensure at least one is selected
                if (!newShowLongTerm && !showShortTerm)
                {
                    showShortTerm = true;
                }
                showLongTerm = newShowLongTerm;
            }
        }

        private void DrawMemoryStats(Rect rect, PawnMemoryComp memoryComp)
        {
            Text.Anchor = TextAnchor.MiddleLeft;
            
            // Use four-layer memory architecture settings
            string stats = $"SCM: {memoryComp.SituationalMemories.Count}/{RimTalkMemoryPatchMod.Settings.maxSituationalMemories} | " +
                          $"ELS: {memoryComp.EventLogMemories.Count}/{RimTalkMemoryPatchMod.Settings.maxEventLogMemories}";
            
            Widgets.Label(rect, stats);
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void DrawMemoryList(Rect rect, PawnMemoryComp memoryComp)
        {
            List<MemoryListEntry> allMemories = new List<MemoryListEntry>();
            
            // Decide which memories to show based on toggle buttons
            if (showShortTerm)
            {
                foreach (var memory in memoryComp.ShortTermMemories)
                {
                    if (filterType == null || memory.type == filterType.Value)
                    {
                        MemoryListEntry entry = new MemoryListEntry();
                        entry.memory = memory;
                        entry.isShortTerm = true;
                        allMemories.Add(entry);
                    }
                }
            }
            
            if (showLongTerm)
            {
                foreach (var memory in memoryComp.LongTermMemories)
                {
                    if (filterType == null || memory.type == filterType.Value)
                    {
                        MemoryListEntry entry = new MemoryListEntry();
                        entry.memory = memory;
                        entry.isShortTerm = false;
                        allMemories.Add(entry);
                    }
                }
            }

            // Fixed row height (truncate content + Tooltip)
            float rowHeight = 80f;
            Rect viewRect = new Rect(0f, 0f, rect.width - 16f, allMemories.Count * rowHeight);
            
            Widgets.BeginScrollView(rect, ref scrollPosition, viewRect);

            float y = 0f;
            foreach (var entry in allMemories)
            {
                Rect rowRect = new Rect(0f, y, viewRect.width, rowHeight - 5f);
                DrawMemoryRow(rowRect, entry.memory, entry.isShortTerm);
                y += rowHeight;
            }

            Widgets.EndScrollView();
        }

        private void DrawMemoryRow(Rect rect, MemoryEntry memory, bool isShortTerm)
        {
            // Background
            Widgets.DrawBoxSolid(rect, new Color(0.2f, 0.2f, 0.2f, 0.5f));
            Widgets.DrawBox(rect);

            Rect innerRect = rect.ContractedBy(5f);

            // Type and time
            Rect headerRect = new Rect(innerRect.x, innerRect.y, innerRect.width, 20f);
            Text.Font = GameFont.Tiny;
            
            // Use translated memory type
            string memoryTypeLabel = ("RimTalk_MemoryType_" + memory.type.ToString()).Translate();
            
            string header = "[" + memoryTypeLabel + "] " + memory.TimeAgoString;
            if (!string.IsNullOrEmpty(memory.relatedPawnName))
                header += " - " + "RimTalk_With".Translate() + " " + memory.relatedPawnName;
            
            Widgets.Label(headerRect, header);

            // Content - fixed height, truncate display, add Tooltip
            Text.Font = GameFont.Small;
            
            // Truncate to suitable length for display
            string displayText = memory.content;
            if (displayText.Length > 80)
            {
                displayText = displayText.Substring(0, 77) + "...";
            }
            
            Rect contentRect = new Rect(innerRect.x, innerRect.y + 22f, innerRect.width, 40f);
            Widgets.Label(contentRect, displayText);
            
            // Add Tooltip to show full content
            if (Mouse.IsOver(contentRect))
            {
                TooltipHandler.TipRegion(contentRect, memory.content);
            }

            // Importance bar
            Rect importanceRect = new Rect(innerRect.x, innerRect.y + 64f, innerRect.width, 8f);
            Widgets.FillableBar(importanceRect, Mathf.Clamp01(memory.importance), 
                BaseContent.WhiteTex, null, false);
            
            Text.Font = GameFont.Small;
        }

        private class MemoryListEntry
        {
            public MemoryEntry memory;
            public bool isShortTerm;
        }
    }
}
