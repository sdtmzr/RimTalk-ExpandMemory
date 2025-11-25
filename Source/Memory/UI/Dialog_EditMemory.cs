using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimTalk.Memory.UI
{
    /// <summary>
    /// Memory Edit Dialog - Four Layer Memory System
    /// </summary>
    public class Dialog_EditMemory : Window
    {
        private MemoryEntry memory;
        private FourLayerMemoryComp memoryComp;
        private string editedContent;
        private string editedNotes;
        private Vector2 scrollPosition;
        private List<string> availableTags;
        private string newTagInput = "";

        public override Vector2 InitialSize => new Vector2(600f, 500f);

        public Dialog_EditMemory(MemoryEntry memory, FourLayerMemoryComp comp)
        {
            this.memory = memory;
            this.memoryComp = comp;
            this.editedContent = memory.content;
            this.editedNotes = memory.notes ?? "";
            // Initialize available tag list
            availableTags = new List<string>
            {
                MemoryTags.Happy,
                MemoryTags.Sad,
                MemoryTags.Angry,
                MemoryTags.Anxious,
                MemoryTags.Calm,
                MemoryTags.Battle,
                MemoryTags.Raid,
                MemoryTags.Injured,
                MemoryTags.Death,
                MemoryTags.TaskCompleted,
                MemoryTags.Chat,
                MemoryTags.DeepTalk,
                MemoryTags.Quarrel,
                MemoryTags.Friendly,
                MemoryTags.Hostile,
                MemoryTags.Cooking,
                MemoryTags.Building,
                MemoryTags.Planting,
                MemoryTags.Mining,
                MemoryTags.Research,
                MemoryTags.Medical,
                MemoryTags.Important,
                MemoryTags.Urgent,
            };
            doCloseButton = false;
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 35f), "Edit Memory");
            Text.Font = GameFont.Small;

            float curY = 45f;

            // Memory info
            Rect infoRect = new Rect(0f, curY, inRect.width, 60f);
            GUI.color = Color.gray;
            Widgets.Label(
                new Rect(infoRect.x, infoRect.y, infoRect.width, 25f),
                $"Type: {memory.TypeName}  |  Layer: {memory.LayerName}  |  Time: {memory.TimeAgoString}"
            );
            Widgets.Label(
                new Rect(infoRect.x, infoRect.y + 25f, infoRect.width, 25f),
                $"Importance: {memory.importance:F2}  |  Activity: {memory.activity:F2}"
            );
            GUI.color = Color.white;
            curY += 65f;

            // Content edit
            Widgets.Label(new Rect(0f, curY, inRect.width, 25f), "Content:");
            curY += 25f;

            Rect contentRect = new Rect(0f, curY, inRect.width, 80f);
            editedContent = Widgets.TextArea(contentRect, editedContent);
            curY += 85f;

            // Notes edit
            Widgets.Label(new Rect(0f, curY, inRect.width, 25f), "Notes:");
            curY += 25f;

            Rect notesRect = new Rect(0f, curY, inRect.width, 60f);
            editedNotes = Widgets.TextArea(notesRect, editedNotes);
            curY += 65f;

            // Tag management
            Widgets.Label(new Rect(0f, curY, inRect.width, 25f), "Tags:");
            curY += 25f;

            DrawTagsSection(new Rect(0f, curY, inRect.width, 100f));
            curY += 105f;

            // Pin option
            Rect pinnedRect = new Rect(0f, curY, inRect.width, 30f);
            bool wasPinned = memory.isPinned;
            Widgets.CheckboxLabeled(
                pinnedRect,
                "Pin this memory (will not be deleted or decayed)",
                ref memory.isPinned
            );
            if (memory.isPinned != wasPinned)
            {
                if (memory.isPinned)
                {
                    memory.AddTag(MemoryTags.Important);
                }
            }
            curY += 35f;

            // Bottom buttons
            float buttonWidth = 120f;
            float buttonY = inRect.height - 40f;

            // Save button
            if (
                Widgets.ButtonText(
                    new Rect(inRect.width - buttonWidth * 2 - 10f, buttonY, buttonWidth, 35f),
                    "Save"
                )
            )
            {
                SaveChanges();
                Close();
            }

            // Cancel button
            if (
                Widgets.ButtonText(
                    new Rect(inRect.width - buttonWidth, buttonY, buttonWidth, 35f),
                    "Cancel"
                )
            )
            {
                Close();
            }
        }

        private void DrawTagsSection(Rect rect)
        {
            Rect viewRect = new Rect(0f, 0f, rect.width - 20f, availableTags.Count * 25f + 40f);
            Widgets.BeginScrollView(rect, ref scrollPosition, viewRect);

            float curY = 0f;

            // Current tags (removable)
            if (memory.tags != null && memory.tags.Any())
            {
                foreach (var tag in memory.tags.ToList())
                {
                    Rect tagRect = new Rect(0f, curY, viewRect.width, 22f);

                    // Tag name
                    Rect labelRect = new Rect(
                        tagRect.x + 5f,
                        tagRect.y,
                        tagRect.width - 70f,
                        tagRect.height
                    );
                    Widgets.Label(labelRect, $"✓ {tag}");

                    // Remove button
                    Rect removeRect = new Rect(tagRect.xMax - 60f, tagRect.y, 55f, 22f);
                    if (Widgets.ButtonText(removeRect, "Remove"))
                    {
                        memory.RemoveTag(tag);
                    }

                    curY += 25f;
                }

                curY += 5f;
                Widgets.DrawLineHorizontal(0f, curY, viewRect.width);
                curY += 10f;
            }

            // Available tags (addable)
            foreach (var tag in availableTags)
            {
                if (memory.tags != null && memory.tags.Contains(tag))
                    continue;

                Rect tagRect = new Rect(0f, curY, viewRect.width, 22f);

                // Tag name
                Rect labelRect = new Rect(
                    tagRect.x + 5f,
                    tagRect.y,
                    tagRect.width - 70f,
                    tagRect.height
                );
                GUI.color = Color.gray;
                Widgets.Label(labelRect, tag);
                GUI.color = Color.white;

                // Add button
                Rect addRect = new Rect(tagRect.xMax - 60f, tagRect.y, 55f, 22f);
                if (Widgets.ButtonText(addRect, "Add"))
                {
                    memory.AddTag(tag);
                }

                curY += 25f;
            }

            // Custom tag input
            curY += 5f;
            Widgets.DrawLineHorizontal(0f, curY, viewRect.width);
            curY += 10f;

            Rect customLabelRect = new Rect(0f, curY, viewRect.width, 22f);
            Widgets.Label(customLabelRect, "Custom Tag:");
            curY += 25f;

            Rect inputRect = new Rect(0f, curY, viewRect.width - 70f, 22f);
            newTagInput = Widgets.TextField(inputRect, newTagInput);

            Rect addCustomRect = new Rect(viewRect.width - 60f, curY, 55f, 22f);
            if (Widgets.ButtonText(addCustomRect, "Add") && !string.IsNullOrWhiteSpace(newTagInput))
            {
                memory.AddTag(newTagInput.Trim());
                newTagInput = "";
            }

            Widgets.EndScrollView();
        }

        private void SaveChanges()
        {
            memoryComp.EditMemory(memory.id, editedContent, editedNotes);

            // Add user edited tag
            if (!memory.tags.Contains(MemoryTags.UserEdited))
            {
                memory.AddTag(MemoryTags.UserEdited);
            }

            Messages.Message($"Memory updated", MessageTypeDefOf.TaskCompletion);
        }
    }
}
