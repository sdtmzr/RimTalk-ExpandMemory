using System.Collections.Generic;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimTalk.Memory.UI
{
    /// <summary>
    /// Dialog for manually creating a memory
    /// </summary>
    public class Dialog_CreateMemory : Window
    {
        private readonly Pawn pawn;
        private readonly FourLayerMemoryComp memoryComp;
        private readonly MemoryLayer targetLayer;
        private readonly MemoryType memoryType;
        
        private string contentText = "";
        private string notesText = "";
        private string tagsText = "";
        private float importance = 0.7f;
        private bool isPinned = false;
        
        private Vector2 scrollPosition = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(600f, 500f);

        public Dialog_CreateMemory(Pawn pawn, FourLayerMemoryComp memoryComp, MemoryLayer targetLayer, MemoryType memoryType)
        {
            this.pawn = pawn;
            this.memoryComp = memoryComp;
            this.targetLayer = targetLayer;
            this.memoryType = memoryType;
            
            this.doCloseButton = true;
            this.doCloseX = true;
            this.forcePause = true;
            this.absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);

            // Title
            Text.Font = GameFont.Medium;
            string layerName = GetLayerDisplayName(targetLayer);
            string typeName = GetTypeDisplayName(memoryType);
            listing.Label($"Add {typeName} to {layerName} for {pawn.LabelShort}");
            Text.Font = GameFont.Small;
            
            listing.Gap();
            listing.GapLine();
            listing.Gap();

            // Memory content
            Rect contentLabelRect = listing.GetRect(24f);
            Widgets.Label(contentLabelRect, "Memory Content:");
            
            Rect contentRect = listing.GetRect(120f);
            contentText = GUI.TextArea(contentRect, contentText);
            
            listing.Gap();

            // Tags (optional)
            listing.Label("Tags (comma separated, optional):");
            tagsText = listing.TextEntry(tagsText);
            
            listing.Gap();

            // Notes (optional)
            listing.Label("Notes (optional):");
            notesText = listing.TextEntry(notesText);
            
            listing.Gap();

            // Importance slider
            listing.Label($"Importance: {importance:F2}");
            importance = listing.Slider(importance, 0.1f, 1.0f);
            
            listing.Gap();

            // Pin checkbox
            listing.CheckboxLabeled("Pin this memory (will not be auto-deleted or decayed)", ref isPinned);
            
            listing.Gap();
            listing.GapLine();
            listing.Gap();

            // Action buttons
            Rect buttonRect = listing.GetRect(35f);
            float buttonWidth = (buttonRect.width - 10f) / 2f;
            
            // Save button
            if (Widgets.ButtonText(new Rect(buttonRect.x, buttonRect.y, buttonWidth, buttonRect.height), "Save"))
            {
                if (string.IsNullOrWhiteSpace(contentText))
                {
                    Messages.Message("Memory content cannot be empty", MessageTypeDefOf.RejectInput);
                }
                else
                {
                    SaveMemory();
                    Close();
                }
            }
            
            // Cancel button
            if (Widgets.ButtonText(new Rect(buttonRect.x + buttonWidth + 10f, buttonRect.y, buttonWidth, buttonRect.height), "Cancel"))
            {
                Close();
            }

            listing.End();
        }

        private void SaveMemory()
        {
            if (memoryComp == null) return;

            var newMemory = new MemoryEntry(
                content: contentText.Trim(),
                type: memoryType,
                layer: targetLayer,
                importance: importance
            );

            // Add tags
            if (!string.IsNullOrWhiteSpace(tagsText))
            {
                string[] tags = tagsText.Split(',');
                foreach (var tag in tags)
                {
                    string trimmedTag = tag.Trim();
                    if (!string.IsNullOrEmpty(trimmedTag))
                    {
                        newMemory.AddTag(trimmedTag);
                    }
                }
            }

            // Add notes
            if (!string.IsNullOrWhiteSpace(notesText))
            {
                newMemory.notes = notesText.Trim();
            }

            // Set pin status
            newMemory.isPinned = isPinned;

            // Add "Manually Added" tag
            newMemory.AddTag("Manually Added");

            // Add to the corresponding memory list based on target layer
            switch (targetLayer)
            {
                case MemoryLayer.EventLog:
                    memoryComp.EventLogMemories.Insert(0, newMemory);
                    Messages.Message($"Memory added to {pawn.LabelShort}'s ELS (Mid-term Memory)", MessageTypeDefOf.TaskCompletion);
                    break;
                    
                case MemoryLayer.Archive:
                    memoryComp.ArchiveMemories.Insert(0, newMemory);
                    Messages.Message($"Memory added to {pawn.LabelShort}'s CLPA (Long-term Memory)", MessageTypeDefOf.TaskCompletion);
                    break;
                    
                default:
                    Log.Warning($"[RimTalk Memory] Manual addition to {targetLayer} layer is not supported");
                    break;
            }
        }

        private string GetLayerDisplayName(MemoryLayer layer)
        {
            switch (layer)
            {
                case MemoryLayer.EventLog:
                    return "ELS (Mid-term Memory)";
                case MemoryLayer.Archive:
                    return "CLPA (Long-term Memory)";
                default:
                    return layer.ToString();
            }
        }

        private string GetTypeDisplayName(MemoryType type)
        {
            switch (type)
            {
                case MemoryType.Action:
                    return "Action Memory";
                case MemoryType.Conversation:
                    return "Conversation Memory";
                default:
                    return type.ToString();
            }
        }
    }
}
