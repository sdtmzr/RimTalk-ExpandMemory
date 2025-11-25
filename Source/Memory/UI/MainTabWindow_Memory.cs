using System.Collections.Generic;
using System.Linq;
using RimTalk.MemoryPatch;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimTalk.Memory.UI
{
    /// <summary>
    /// Main tab window for viewing colonist memories - appears in bottom menu bar
    /// </summary>
    public class MainTabWindow_Memory : MainTabWindow
    {
        private Vector2 scrollPosition = Vector2.zero;
        private MemoryType? filterType = null;
        private Pawn selectedPawn = null;

        // Four-layer memory display toggles
        private bool showABM = true; // Ultra-short-term
        private bool showSCM = true; // Short-term
        private bool showELS = true; // Mid-term
        private bool showCLPA = true; // Long-term
        private PawnMemoryComp currentMemoryComp = null; // Store current memory comp reference

        public override Vector2 RequestedTabSize
        {
            get { return new Vector2(1010f, 640f); }
        }

        public override void DoWindowContents(Rect inRect)
        {
            // Pawn selection
            Rect pawnSelectRect = new Rect(0f, 0f, inRect.width, 50f);
            DrawPawnSelection(pawnSelectRect);

            if (selectedPawn == null)
            {
                Rect noPawnRect = new Rect(0f, 60f, inRect.width, 100f);
                Text.Anchor = TextAnchor.MiddleCenter;
                Text.Font = GameFont.Medium;
                Widgets.Label(noPawnRect, "RimTalk_SelectColonist".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
                return;
            }

            var memoryComp = selectedPawn.TryGetComp<PawnMemoryComp>();
            if (memoryComp == null)
            {
                Rect noMemoryRect = new Rect(0f, 60f, inRect.width, 100f);
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(noMemoryRect, "RimTalk_NoMemoryComponent".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                return;
            }

            currentMemoryComp = memoryComp; // 保存引用
            Rect contentRect = new Rect(0f, 60f, inRect.width, inRect.height - 60f);
            DrawMemoryContent(contentRect, memoryComp);
        }

        private void DrawPawnSelection(Rect rect)
        {
            Text.Font = GameFont.Small;

            // Get all colonists
            List<Pawn> colonists = Find.CurrentMap?.mapPawns?.FreeColonists?.ToList();
            if (colonists == null || colonists.Count == 0)
            {
                Widgets.Label(rect, "RimTalk_NoColonists".Translate());
                return;
            }

            // Dropdown for colonist selection
            Rect labelRect = new Rect(rect.x, rect.y, 150f, rect.height);
            Widgets.Label(labelRect, "RimTalk_SelectColonist".Translate() + ":");

            Rect buttonRect = new Rect(rect.x + 160f, rect.y, 300f, 35f);
            string buttonLabel =
                selectedPawn != null
                    ? selectedPawn.LabelShort
                    : (string)"RimTalk_ChooseColonist".Translate();

            if (Widgets.ButtonText(buttonRect, buttonLabel))
            {
                List<FloatMenuOption> options = new List<FloatMenuOption>();
                foreach (var pawn in colonists)
                {
                    Pawn p = pawn; // Capture for lambda
                    options.Add(
                        new FloatMenuOption(
                            pawn.LabelShort,
                            delegate
                            {
                                selectedPawn = p;
                            }
                        )
                    );
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }

            // Summarize button (SCM → ELS)
            if (selectedPawn != null)
            {
                Rect summarizeButtonRect = new Rect(rect.x + 470f, rect.y, 180f, 35f);
                string summarizeLabel = "Summarize Now (SCM→ELS)";

                var memoryComp = selectedPawn.TryGetComp<PawnMemoryComp>();
                bool canSummarize =
                    memoryComp != null && memoryComp.GetSituationalMemoryCount() > 0;

                if (!canSummarize)
                {
                    GUI.color = Color.gray;
                    summarizeLabel = "Summarize Now (No SCM Memory)";
                }

                if (Widgets.ButtonText(summarizeButtonRect, summarizeLabel))
                {
                    if (canSummarize)
                    {
                        Log.Message(
                            $"[RimTalk Memory] 🔄 Manual summarization triggered for {selectedPawn.LabelShort}"
                        );
                        memoryComp.DailySummarization();
                        Messages.Message(
                            $"Short-term memories of {selectedPawn.LabelShort} have been summarized to mid-term",
                            MessageTypeDefOf.TaskCompletion
                        );
                    }
                }

                GUI.color = Color.white;

                // Summarize all colonists button
                Rect summarizeAllButtonRect = new Rect(rect.x + 660f, rect.y, 180f, 35f);
                if (Widgets.ButtonText(summarizeAllButtonRect, "Summarize All Colonists"))
                {
                    int count = 0;
                    foreach (var map in Find.Maps)
                    {
                        foreach (var pawn in map.mapPawns.FreeColonists)
                        {
                            var comp = pawn.TryGetComp<PawnMemoryComp>();
                            if (comp != null && comp.GetSituationalMemoryCount() > 0)
                            {
                                comp.DailySummarization();
                                count++;
                            }
                        }
                    }

                    Log.Message(
                        $"[RimTalk Memory] 🔄 Manual summarization triggered for {count} colonists"
                    );
                    Messages.Message(
                        $"Memory summarization performed for {count} colonists",
                        MessageTypeDefOf.TaskCompletion
                    );
                }

                // === CLPA Archive button (aligned) ===
                Rect archiveButtonRect = new Rect(rect.x + 470f, rect.y + 40f, 180f, 35f);
                string archiveLabel = "Archive Now (ELS→CLPA)";

                var archiveComp = selectedPawn.TryGetComp<PawnMemoryComp>();
                bool canArchive = archiveComp != null && archiveComp.GetEventLogMemoryCount() > 0;

                if (!canArchive)
                {
                    GUI.color = Color.gray;
                    archiveLabel = "Archive Now (No ELS Memory)";
                }

                if (Widgets.ButtonText(archiveButtonRect, archiveLabel))
                {
                    if (canArchive)
                    {
                        Log.Message(
                            $"[RimTalk Memory] 📚 Manual archiving triggered for {selectedPawn.LabelShort}"
                        );
                        archiveComp.ManualArchive();
                        Messages.Message(
                            $"Mid-term memories of {selectedPawn.LabelShort} have been archived to long-term",
                            MessageTypeDefOf.TaskCompletion
                        );
                    }
                }

                GUI.color = Color.white;

                // Archive all colonists button (CLPA)
                Rect archiveAllButtonRect = new Rect(rect.x + 660f, rect.y + 40f, 180f, 35f);
                if (Widgets.ButtonText(archiveAllButtonRect, "Archive All Colonists"))
                {
                    int count = 0;
                    foreach (var map in Find.Maps)
                    {
                        foreach (var pawn in map.mapPawns.FreeColonists)
                        {
                            var comp = pawn.TryGetComp<PawnMemoryComp>();
                            if (comp != null && comp.GetEventLogMemoryCount() > 0)
                            {
                                comp.ManualArchive();
                                count++;
                            }
                        }
                    }

                    Log.Message(
                        $"[RimTalk Memory] 📚 Manual archiving triggered for {count} colonists"
                    );
                    Messages.Message(
                        $"Memory archiving performed for {count} colonists",
                        MessageTypeDefOf.TaskCompletion
                    );
                }
            }

            // Auto-select if only one colonist or none selected
            if (selectedPawn == null && colonists.Count > 0)
            {
                selectedPawn = colonists[0];
            }
        }

        private void DrawMemoryContent(Rect rect, PawnMemoryComp memoryComp)
        {
            GUI.BeginGroup(rect);

            // Header
            Rect headerRect = new Rect(0f, 0f, rect.width, 40f);
            Text.Font = GameFont.Medium;
            Widgets.Label(
                headerRect,
                TranslatorFormattedStringExtensions.Translate(
                    "RimTalk_MemoryTitle",
                    selectedPawn.LabelShort
                )
            );
            Text.Font = GameFont.Small;

            // Filter buttons
            Rect filterRect = new Rect(0f, 45f, rect.width, 30f);
            DrawFilterButtons(filterRect);

            // Memory type toggle buttons (short-term/long-term switch)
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

        private void DrawMemoryStats(Rect rect, PawnMemoryComp memoryComp)
        {
            // 获取四层记忆组件
            FourLayerMemoryComp fourLayerComp = memoryComp as FourLayerMemoryComp;

            if (fourLayerComp != null)
            {
                // 四层记忆统计
                Text.Anchor = TextAnchor.MiddleLeft;

                string stats = string.Format(
                    "ABM: {0}/3 | SCM: {1}/20 | ELS: {2}/50 | CLPA: {3}",
                    fourLayerComp.ActiveMemories.Count,
                    fourLayerComp.SituationalMemories.Count,
                    fourLayerComp.EventLogMemories.Count,
                    fourLayerComp.ArchiveMemories.Count
                );

                Widgets.Label(rect, stats);
                Text.Anchor = TextAnchor.UpperLeft;
            }
        }

        private void DrawFilterButtons(Rect rect)
        {
            // 只显示实际使用的类型
            var types = new List<MemoryType> { MemoryType.Conversation, MemoryType.Action };

            int totalButtons = types.Count + 1; // include "All"
            float buttonWidth = rect.width / totalButtons;

            // All button
            Rect allRect = new Rect(rect.x, rect.y, buttonWidth, rect.height);
            if (Widgets.ButtonText(allRect, "RimTalk_Filter_All".Translate()))
            {
                filterType = null;
            }

            // Specific types
            for (int i = 0; i < types.Count; i++)
            {
                MemoryType type = types[i];
                Rect buttonRect = new Rect(
                    rect.x + buttonWidth * (i + 1),
                    rect.y,
                    buttonWidth,
                    rect.height
                );
                string buttonLabel = ("RimTalk_Filter_" + type.ToString()).Translate();
                if (Widgets.ButtonText(buttonRect, buttonLabel))
                {
                    filterType = type;
                }
            }
        }

        private void DrawMemoryTypeToggles(Rect rect)
        {
            float buttonWidth = rect.width / 4f; // 4 buttons
            float spacing = 2f;

            // ABM button (Ultra-short-term)
            Rect abmRect = new Rect(rect.x, rect.y, buttonWidth - spacing, rect.height);
            string abmLabel = "ABM" + (showABM ? " ✓" : "");
            if (Widgets.ButtonText(abmRect, abmLabel))
            {
                showABM = !showABM;
            }
            if (Mouse.IsOver(abmRect))
            {
                TooltipHandler.TipRegion(
                    abmRect,
                    "Ultra-short-term Memory (Active Buffer Memory)\nCurrent dialog context\n\nLeft click: Show/Hide"
                );
            }

            // SCM button (Short-term)
            Rect scmRect = new Rect(
                rect.x + buttonWidth,
                rect.y,
                buttonWidth - spacing,
                rect.height
            );
            string scmLabel = "SCM" + (showSCM ? " ✓" : "");
            if (Widgets.ButtonText(scmRect, scmLabel))
            {
                showSCM = !showSCM;
            }
            if (Mouse.IsOver(scmRect))
            {
                TooltipHandler.TipRegion(
                    scmRect,
                    "Short-term Memory (Situational Context Memory)\nRecent events and interactions\n\nLeft click: Show/Hide"
                );
            }

            // ELS button (Mid-term) - supports right-click add
            Rect elsRect = new Rect(
                rect.x + buttonWidth * 2,
                rect.y,
                buttonWidth - spacing,
                rect.height
            );
            string elsLabel = "ELS" + (showELS ? " ✓" : "");

            // Prioritize right-click detection (before button draw)
            if (
                Mouse.IsOver(elsRect)
                && Event.current.type == EventType.MouseDown
                && Event.current.button == 1
            )
            {
                Event.current.Use();
                ShowAddMemoryContextMenu(MemoryLayer.EventLog);
            }
            // Left click toggle
            else if (Widgets.ButtonText(elsRect, elsLabel))
            {
                showELS = !showELS;
            }

            if (Mouse.IsOver(elsRect))
            {
                TooltipHandler.TipRegion(
                    elsRect,
                    "Mid-term Memory (Event Log Summary)\nAI summarized stage events\n\nLeft click: Show/Hide\nRight click: Add memory to this layer"
                );
            }

            // CLPA button (Long-term) - supports right-click add
            Rect clpaRect = new Rect(
                rect.x + buttonWidth * 3,
                rect.y,
                buttonWidth - spacing,
                rect.height
            );
            string clpaLabel = "CLPA" + (showCLPA ? " ✓" : "");

            // Prioritize right-click detection (before button draw)
            if (
                Mouse.IsOver(clpaRect)
                && Event.current.type == EventType.MouseDown
                && Event.current.button == 1
            )
            {
                Event.current.Use();
                ShowAddMemoryContextMenu(MemoryLayer.Archive);
            }
            // Left click toggle
            else if (Widgets.ButtonText(clpaRect, clpaLabel))
            {
                showCLPA = !showCLPA;
            }

            if (Mouse.IsOver(clpaRect))
            {
                TooltipHandler.TipRegion(
                    clpaRect,
                    "Long-term Memory (Colony Lore & Persona Archive)\nCore persona and important milestones\n\nLeft click: Show/Hide\nRight click: Add memory to this layer"
                );
            }
        }

        /// <summary>
        /// 显示添加记忆的上下文菜单
        /// </summary>
        private void ShowAddMemoryContextMenu(MemoryLayer targetLayer)
        {
            if (selectedPawn == null || currentMemoryComp == null)
                return;

            string layerName =
                targetLayer == MemoryLayer.EventLog
                    ? "ELS (Mid-term Memory)"
                    : "CLPA (Long-term Memory)";

            List<FloatMenuOption> options = new List<FloatMenuOption>();

            // Option 1: Add Action Memory
            options.Add(
                new FloatMenuOption(
                    $"Add Action Memory to {layerName}",
                    delegate
                    {
                        Find.WindowStack.Add(
                            new Dialog_CreateMemory(
                                selectedPawn,
                                currentMemoryComp as FourLayerMemoryComp,
                                targetLayer,
                                MemoryType.Action
                            )
                        );
                    }
                )
            );

            // Option 2: Add Conversation Memory
            options.Add(
                new FloatMenuOption(
                    $"Add Conversation Memory to {layerName}",
                    delegate
                    {
                        Find.WindowStack.Add(
                            new Dialog_CreateMemory(
                                selectedPawn,
                                currentMemoryComp as FourLayerMemoryComp,
                                targetLayer,
                                MemoryType.Conversation
                            )
                        );
                    }
                )
            );

            Find.WindowStack.Add(new FloatMenu(options));
        }

        /// <summary>
        /// 显示清除确认对话框
        /// </summary>
        private void ShowClearConfirmation(PawnMemoryComp memoryComp, ClearType clearType)
        {
            string title = "";
            string message = "";

            switch (clearType)
            {
                case ClearType.All:
                    title = "Confirm Clear All Memories";
                    message =
                        $"Are you sure you want to clear all memories of {selectedPawn.LabelShort}?\n\n"
                        + $"This will delete {memoryComp.ShortTermMemories.Count} short-term memories and "
                        + $"{memoryComp.LongTermMemories.Count} long-term memories.\n\n"
                        + "This action cannot be undone!";
                    break;

                case ClearType.ShortTerm:
                    title = "Confirm Clear Short-term Memories";
                    message =
                        $"Are you sure you want to clear short-term memories of {selectedPawn.LabelShort}?\n\n"
                        + $"This will delete {memoryComp.ShortTermMemories.Count} short-term memories.\n\n"
                        + "This action cannot be undone!";
                    break;

                case ClearType.LongTerm:
                    title = "Confirm Clear Long-term Memories";
                    message =
                        $"Are you sure you want to clear long-term memories of {selectedPawn.LabelShort}?\n\n"
                        + $"This will delete {memoryComp.LongTermMemories.Count} long-term memories.\n\n"
                        + "This action cannot be undone!";
                    break;
            }

            Dialog_MessageBox confirmDialog = Dialog_MessageBox.CreateConfirmation(
                message,
                delegate
                {
                    // Confirm clear
                    switch (clearType)
                    {
                        case ClearType.All:
                            memoryComp.ClearAllMemories();
                            Messages.Message(
                                $"All memories of {selectedPawn.LabelShort} have been cleared",
                                MessageTypeDefOf.TaskCompletion
                            );
                            break;

                        case ClearType.ShortTerm:
                            memoryComp.ClearShortTermMemories();
                            Messages.Message(
                                $"Short-term memories of {selectedPawn.LabelShort} have been cleared",
                                MessageTypeDefOf.TaskCompletion
                            );
                            break;

                        case ClearType.LongTerm:
                            memoryComp.ClearLongTermMemories();
                            Messages.Message(
                                $"Long-term memories of {selectedPawn.LabelShort} have been cleared",
                                MessageTypeDefOf.TaskCompletion
                            );
                            break;
                    }
                },
                true,
                title
            );

            Find.WindowStack.Add(confirmDialog);
        }

        private enum ClearType
        {
            All,
            ShortTerm,
            LongTerm,
        }

        private void DrawMemoryList(Rect rect, PawnMemoryComp memoryComp)
        {
            List<MemoryListEntry> allMemories = new List<MemoryListEntry>();

            // 获取四层记忆组件
            FourLayerMemoryComp fourLayerComp = memoryComp as FourLayerMemoryComp;

            if (fourLayerComp != null)
            {
                // 四层架构显示
                if (showABM)
                {
                    foreach (var memory in fourLayerComp.ActiveMemories)
                    {
                        if (filterType == null || memory.type == filterType.Value)
                        {
                            allMemories.Add(
                                new MemoryListEntry { memory = memory, layer = MemoryLayer.Active }
                            );
                        }
                    }
                }

                if (showSCM)
                {
                    foreach (var memory in fourLayerComp.SituationalMemories)
                    {
                        if (filterType == null || memory.type == filterType.Value)
                        {
                            allMemories.Add(
                                new MemoryListEntry
                                {
                                    memory = memory,
                                    layer = MemoryLayer.Situational,
                                }
                            );
                        }
                    }
                }

                if (showELS)
                {
                    foreach (var memory in fourLayerComp.EventLogMemories)
                    {
                        if (filterType == null || memory.type == filterType.Value)
                        {
                            allMemories.Add(
                                new MemoryListEntry
                                {
                                    memory = memory,
                                    layer = MemoryLayer.EventLog,
                                }
                            );
                        }
                    }
                }

                if (showCLPA)
                {
                    foreach (var memory in fourLayerComp.ArchiveMemories)
                    {
                        if (filterType == null || memory.type == filterType.Value)
                        {
                            allMemories.Add(
                                new MemoryListEntry { memory = memory, layer = MemoryLayer.Archive }
                            );
                        }
                    }
                }
            }

            // 动态行高
            float totalHeight = 0f;
            var rowHeights = new List<float>();
            foreach (var entry in allMemories)
            {
                float height = GetRowHeight(entry.layer);
                rowHeights.Add(height);
                totalHeight += height;
            }

            Rect viewRect = new Rect(0f, 0f, rect.width - 16f, totalHeight);

            Widgets.BeginScrollView(rect, ref scrollPosition, viewRect);

            float y = 0f;
            for (int i = 0; i < allMemories.Count; i++)
            {
                var entry = allMemories[i];
                float height = rowHeights[i];
                Rect rowRect = new Rect(0f, y, viewRect.width, height - 5f);
                DrawMemoryRow(rowRect, entry.memory, entry.layer);
                y += height;
            }

            Widgets.EndScrollView();
        }

        private float GetRowHeight(MemoryLayer layer)
        {
            switch (layer)
            {
                case MemoryLayer.Active:
                    return 70f; // ABM most compact
                case MemoryLayer.Situational:
                    return 85f; // SCM slightly larger
                case MemoryLayer.EventLog:
                    return 110f; // ELS medium (AI summary content longer)
                case MemoryLayer.Archive:
                    return 130f; // CLPA largest (important content)
                default:
                    return 85f;
            }
        }

        private void DrawMemoryRow(Rect rect, MemoryEntry memory, MemoryLayer layer)
        {
            // Background - use different color by layer
            Color bgColor;
            switch (layer)
            {
                case MemoryLayer.Active:
                    bgColor = new Color(0.3f, 0.4f, 0.5f, 0.5f); // ABM: light blue
                    break;
                case MemoryLayer.Situational:
                    bgColor = new Color(0.2f, 0.3f, 0.4f, 0.5f); // SCM: medium blue
                    break;
                case MemoryLayer.EventLog:
                    bgColor = new Color(0.3f, 0.25f, 0.2f, 0.5f); // ELS: brown
                    break;
                case MemoryLayer.Archive:
                    bgColor = new Color(0.25f, 0.2f, 0.25f, 0.5f); // CLPA: purple
                    break;
                default:
                    bgColor = new Color(0.2f, 0.2f, 0.2f, 0.5f);
                    break;
            }

            // If pinned, use gold
            if (memory.isPinned)
            {
                bgColor = new Color(0.3f, 0.25f, 0.1f, 0.5f);
            }

            Widgets.DrawBoxSolid(rect, bgColor);
            Widgets.DrawBox(rect);

            Rect innerRect = rect.ContractedBy(5f);

            // Button area (right)
            float buttonWidth = 50f;
            float buttonSpacing = 5f;
            float buttonsStartX = innerRect.xMax - (buttonWidth * 3 + buttonSpacing * 2);
            float buttonY = innerRect.y;

            // Edit button
            Rect editButtonRect = new Rect(buttonsStartX, buttonY, buttonWidth, 25f);
            if (Widgets.ButtonText(editButtonRect, "Edit"))
            {
                Find.WindowStack.Add(
                    new Dialog_EditMemory(memory, currentMemoryComp as FourLayerMemoryComp)
                );
            }
            TooltipHandler.TipRegion(editButtonRect, "Edit this memory's content, tags, and notes");

            // Pin button
            Rect pinButtonRect = new Rect(
                buttonsStartX + buttonWidth + buttonSpacing,
                buttonY,
                buttonWidth,
                25f
            );
            string pinLabel = memory.isPinned ? "Pinned" : "Pin";
            if (Widgets.ButtonText(pinButtonRect, pinLabel))
            {
                memory.isPinned = !memory.isPinned;
                if (currentMemoryComp is FourLayerMemoryComp fourLayerComp)
                {
                    fourLayerComp.PinMemory(memory.id, memory.isPinned);
                }
            }
            string pinTooltip = memory.isPinned
                ? "Unpin this memory"
                : "Pin this memory (will not be deleted or decayed)";
            TooltipHandler.TipRegion(pinButtonRect, pinTooltip);

            // Delete button
            Rect deleteButtonRect = new Rect(
                buttonsStartX + (buttonWidth + buttonSpacing) * 2,
                buttonY,
                buttonWidth,
                25f
            );
            if (Widgets.ButtonText(deleteButtonRect, "Delete"))
            {
                Find.WindowStack.Add(
                    Dialog_MessageBox.CreateConfirmation(
                        "Confirm delete this memory?",
                        delegate
                        {
                            if (currentMemoryComp is FourLayerMemoryComp fourLayerComp)
                            {
                                fourLayerComp.DeleteMemory(memory.id);
                                Messages.Message("Memory deleted", MessageTypeDefOf.TaskCompletion);
                            }
                        },
                        true
                    )
                );
            }
            TooltipHandler.TipRegion(deleteButtonRect, "Permanently delete this memory");

            // Type, time, and layer indicator
            Rect headerRect = new Rect(
                innerRect.x,
                innerRect.y,
                buttonsStartX - innerRect.x - 10f,
                20f
            );
            Text.Font = GameFont.Tiny;

            string memoryTypeLabel = ("RimTalk_MemoryType_" + memory.type.ToString()).Translate();

            // 显示层级信息（使用缩写）
            string layerLabel = "";
            switch (layer)
            {
                case MemoryLayer.Active:
                    layerLabel = "[ABM]";
                    break;
                case MemoryLayer.Situational:
                    layerLabel = "[SCM]";
                    break;
                case MemoryLayer.EventLog:
                    layerLabel = "[ELS]";
                    break;
                case MemoryLayer.Archive:
                    layerLabel = "[CLPA]";
                    break;
            }

            string header = $"{layerLabel} [{memoryTypeLabel}] {memory.TimeAgoString}";
            if (!string.IsNullOrEmpty(memory.relatedPawnName))
                header += " - " + "RimTalk_With".Translate() + " " + memory.relatedPawnName;

            // 如果有标签，显示
            if (memory.tags != null && memory.tags.Any())
            {
                header += $" | Tags: {string.Join(", ", memory.tags.Take(2))}";
                if (memory.tags.Count > 2)
                    header += "...";
            }

            Widgets.Label(headerRect, header);

            // Content - display length by layer
            Text.Font = GameFont.Small;

            int maxLength = GetContentMaxLength(layer);
            string displayText = memory.content;
            bool isTruncated = false;

            if (displayText.Length > maxLength)
            {
                displayText = displayText.Substring(0, maxLength - 3) + "...";
                isTruncated = true;
            }

            float contentHeight = GetContentHeight(layer);
            Rect contentRect = new Rect(
                innerRect.x,
                innerRect.y + 27f,
                innerRect.width,
                contentHeight
            );

            // Use TextArea for multiline display
            GUI.enabled = false; // Read-only
            Text.Font = GetContentFont(layer);
            displayText = GUI.TextArea(contentRect, displayText);
            GUI.enabled = true;
            Text.Font = GameFont.Small;

            // Full content Tooltip
            if (isTruncated || memory.content.Length > maxLength)
            {
                Rect tooltipRect = new Rect(
                    contentRect.x,
                    contentRect.y,
                    contentRect.width,
                    contentHeight
                );
                if (Mouse.IsOver(tooltipRect))
                {
                    // Multiline tooltip, include notes
                    string tooltipText = memory.content;
                    if (!string.IsNullOrEmpty(memory.notes))
                    {
                        tooltipText += "\n\nNotes: " + memory.notes;
                    }
                    TooltipHandler.TipRegion(tooltipRect, tooltipText);
                }
            }

            // Importance and Activity bars
            float barY = innerRect.y + 27f + contentHeight + 2f;

            // Importance bar
            Rect importanceRect = new Rect(innerRect.x, barY, innerRect.width / 2 - 2f, 8f);
            Widgets.FillableBar(
                importanceRect,
                Mathf.Clamp01(memory.importance),
                Texture2D.whiteTexture,
                BaseContent.ClearTex,
                false
            );
            TooltipHandler.TipRegion(importanceRect, $"Importance: {memory.importance:F2}");

            // Activity bar
            Rect activityRect = new Rect(
                innerRect.x + innerRect.width / 2 + 2f,
                barY,
                innerRect.width / 2 - 2f,
                8f
            );
            Widgets.FillableBar(
                activityRect,
                Mathf.Clamp01(memory.activity),
                Texture2D.whiteTexture,
                BaseContent.ClearTex,
                false
            );
            TooltipHandler.TipRegion(activityRect, $"Activity: {memory.activity:F2}");

            Text.Font = GameFont.Small;
        }

        private int GetContentMaxLength(MemoryLayer layer)
        {
            switch (layer)
            {
                case MemoryLayer.Active:
                    return 60; // ABM: shortest
                case MemoryLayer.Situational:
                    return 100; // SCM
                case MemoryLayer.EventLog:
                    return 200; // ELS: AI summary
                case MemoryLayer.Archive:
                    return 300; // CLPA: longest
                default:
                    return 100;
            }
        }

        private float GetContentHeight(MemoryLayer layer)
        {
            switch (layer)
            {
                case MemoryLayer.Active:
                    return 30f;
                case MemoryLayer.Situational:
                    return 45f;
                case MemoryLayer.EventLog:
                    return 70f;
                case MemoryLayer.Archive:
                    return 90f;
                default:
                    return 45f;
            }
        }

        private GameFont GetContentFont(MemoryLayer layer)
        {
            switch (layer)
            {
                case MemoryLayer.Active:
                case MemoryLayer.Situational:
                    return GameFont.Small;
                case MemoryLayer.EventLog:
                case MemoryLayer.Archive:
                    return GameFont.Tiny; // Smaller font for more content
                default:
                    return GameFont.Small;
            }
        }

        private class MemoryListEntry
        {
            public MemoryEntry memory;
            public MemoryLayer layer;
        }
    }
}
