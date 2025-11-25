using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimTalk.Memory.UI
{
    /// <summary>
    /// Common Knowledge Library Management Window
    /// </summary>
    public class Dialog_CommonKnowledge : Window
    {
        private CommonKnowledgeLibrary library;
        private Vector2 scrollPosition;
        private string searchFilter = "";
        private CommonKnowledgeEntry selectedEntry = null;
        private bool editMode = false;
        
        // Edit fields
        private string editTag = "";
        private string editContent = "";
        private float editImportance = 0.5f;
        private string editKeywords = ""; // New: keyword edit field
        
        // Import text
        private string importText = "";

        public override Vector2 InitialSize => new Vector2(900f, 700f);

        public Dialog_CommonKnowledge(CommonKnowledgeLibrary library)
        {
            this.library = library;
            this.doCloseX = true;
            this.doCloseButton = true;
            this.closeOnClickedOutside = false;
            this.absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            float yPos = 0f;

            // Toolbar - start directly from the top
            Rect toolbarRect = new Rect(0f, yPos, inRect.width, 40f);
            DrawToolbar(toolbarRect);
            yPos += 45f;

            // Search box
            Rect searchRect = new Rect(0f, yPos, 300f, 30f);
            searchFilter = Widgets.TextField(searchRect, searchFilter);

            // Statistics
            Rect statsRect = new Rect(310f, yPos, 300f, 30f);
            int enabledCount = library.Entries.Count(e => e.isEnabled);
            Widgets.Label(statsRect, $"Total: {library.Entries.Count} | Enabled: {enabledCount}");
            yPos += 35f;

            // Left list
            Rect listRect = new Rect(0f, yPos, 450f, inRect.height - yPos - 50f);
            DrawEntryList(listRect);

            // Right detail/edit area
            Rect detailRect = new Rect(460f, yPos, inRect.width - 460f, inRect.height - yPos - 50f);
            if (editMode)
                DrawEditPanel(detailRect);
            else
                DrawDetailPanel(detailRect);
        }

        private void DrawToolbar(Rect rect)
        {
            float buttonWidth = 100f;
            float spacing = 5f;
            float x = 0f;

            // New button
            if (Widgets.ButtonText(new Rect(x, 0f, buttonWidth, 35f), "New"))
            {
                CreateNewEntry();
            }
            x += buttonWidth + spacing;

            // Import button
            if (Widgets.ButtonText(new Rect(x, 0f, buttonWidth, 35f), "Import"))
            {
                ShowImportDialog();
            }
            x += buttonWidth + spacing;

            // Export button
            if (Widgets.ButtonText(new Rect(x, 0f, buttonWidth, 35f), "Export"))
            {
                ExportToFile();
            }
            x += buttonWidth + spacing;

            // Delete button
            if (selectedEntry != null)
            {
                if (Widgets.ButtonText(new Rect(x, 0f, buttonWidth, 35f), "Delete"))
                {
                    DeleteSelectedEntry();
                }
                x += buttonWidth + spacing;
            }

            // Clear All button
            if (Widgets.ButtonText(new Rect(x, 0f, buttonWidth, 35f), "Clear All"))
            {
                ClearAllEntries();
            }
        }

        private void DrawEntryList(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.2f, 0.2f, 0.2f, 0.5f));
            
            var entries = library.Entries;
            
            // Apply search filter
            if (!string.IsNullOrEmpty(searchFilter))
            {
                entries = entries.Where(e => 
                    (e.tag != null && e.tag.Contains(searchFilter)) ||
                    (e.content != null && e.content.Contains(searchFilter))
                ).ToList();
            }

            float viewHeight = entries.Count * 80f;
            Rect viewRect = new Rect(0f, 0f, rect.width - 20f, viewHeight);
            
            Widgets.BeginScrollView(rect, ref scrollPosition, viewRect);

            float y = 0f;
            foreach (var entry in entries)
            {
                Rect entryRect = new Rect(5f, y, viewRect.width - 10f, 75f);
                DrawEntryRow(entryRect, entry);
                y += 80f;
            }

            Widgets.EndScrollView();
        }

        private void DrawEntryRow(Rect rect, CommonKnowledgeEntry entry)
        {
            bool isSelected = selectedEntry == entry;
            
            if (isSelected)
            {
                Widgets.DrawHighlight(rect);
            }

            if (Widgets.ButtonInvisible(rect))
            {
                selectedEntry = entry;
                editMode = false;
            }

            Rect innerRect = rect.ContractedBy(5f);
            
            // Enabled checkbox
            Rect checkboxRect = new Rect(innerRect.x, innerRect.y + 5f, 24f, 24f);
            bool wasEnabled = entry.isEnabled;
            Widgets.Checkbox(checkboxRect.x, checkboxRect.y, ref entry.isEnabled);
            
            if (entry.isEnabled != wasEnabled)
            {
                // Logic when status changes
            }

            // Tag
            Rect tagRect = new Rect(innerRect.x + 30f, innerRect.y, 120f, 25f);
            GUI.color = entry.isEnabled ? Color.white : Color.gray;
            Widgets.Label(tagRect, $"[{entry.tag}]");
            
            // Content preview
            Rect contentRect = new Rect(innerRect.x + 30f, innerRect.y + 25f, innerRect.width - 30f, 40f);
            string preview = entry.content.Length > 60 ? entry.content.Substring(0, 60) + "..." : entry.content;
            Widgets.Label(contentRect, preview);
            
            GUI.color = Color.white;
        }

        private void DrawDetailPanel(Rect rect)
        {
            if (selectedEntry == null)
            {
                Widgets.Label(rect, "Please select a common knowledge entry");
                return;
            }

            Widgets.DrawBoxSolid(rect, new Color(0.2f, 0.2f, 0.2f, 0.3f));
            Rect innerRect = rect.ContractedBy(10f);
            
            float y = 0f;

            // Tag
            Widgets.Label(new Rect(innerRect.x, y, 100f, 25f), "Tag:");
            Widgets.Label(new Rect(innerRect.x + 100f, y, innerRect.width - 100f, 25f), selectedEntry.tag);
            y += 30f;

            // Importance
            Widgets.Label(new Rect(innerRect.x, y, 100f, 25f), "Importance:");
            Widgets.Label(new Rect(innerRect.x + 100f, y, innerRect.width - 100f, 25f), selectedEntry.importance.ToString("F2"));
            y += 30f;

            // Enabled status
            Widgets.Label(new Rect(innerRect.x, y, 100f, 25f), "Status:");
            Widgets.Label(new Rect(innerRect.x + 100f, y, innerRect.width - 100f, 25f), selectedEntry.isEnabled ? "Enabled" : "Disabled");
            y += 30f;

            // Keywords
            if (selectedEntry.keywords != null && selectedEntry.keywords.Any())
            {
                Widgets.Label(new Rect(innerRect.x, y, innerRect.width, 25f), "Keywords:");
                y += 25f;
                
                string keywordsText = string.Join(", ", selectedEntry.keywords.Take(10));
                Widgets.Label(new Rect(innerRect.x, y, innerRect.width, 50f), keywordsText);
                y += 55f;
            }

            // Content
            Widgets.Label(new Rect(innerRect.x, y, innerRect.width, 25f), "Content:");
            y += 25f;
            
            Rect contentRect = new Rect(innerRect.x, y, innerRect.width, innerRect.height - y - 50f);
            Widgets.TextArea(contentRect, selectedEntry.content, true);

            // Edit button
            Rect editButtonRect = new Rect(innerRect.x, innerRect.yMax - 40f, 100f, 35f);
            if (Widgets.ButtonText(editButtonRect, "Edit"))
            {
                StartEdit(selectedEntry);
            }
        }

        private void DrawEditPanel(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.2f, 0.2f, 0.2f, 0.3f));
            Rect innerRect = rect.ContractedBy(10f);
            
            float y = 0f;

            // Tag
            Widgets.Label(new Rect(innerRect.x, y, 100f, 25f), "Tag:");
            editTag = Widgets.TextField(new Rect(innerRect.x + 100f, y, innerRect.width - 100f, 25f), editTag);
            y += 30f;

            // Importance
            Widgets.Label(new Rect(innerRect.x, y, 100f, 25f), $"Importance: {editImportance:F2}");
            editImportance = Widgets.HorizontalSlider(new Rect(innerRect.x + 100f, y, innerRect.width - 100f, 25f), editImportance, 0f, 1f);
            y += 35f;

            // Keywords
            Widgets.Label(new Rect(innerRect.x, y, innerRect.width, 25f), "Keywords (comma separated, leave blank for auto extraction):");
            y += 25f;
            Rect keywordsRect = new Rect(innerRect.x, y, innerRect.width, 25f);
            editKeywords = Widgets.TextField(keywordsRect, editKeywords);
            y += 30f;

            // Content
            Widgets.Label(new Rect(innerRect.x, y, innerRect.width, 25f), "Content:");
            y += 25f;
            
            Rect contentRect = new Rect(innerRect.x, y, innerRect.width, innerRect.height - y - 50f);
            editContent = Widgets.TextArea(contentRect, editContent);

            // Button row
            Rect buttonRect = new Rect(innerRect.x, innerRect.yMax - 40f, 100f, 35f);
            
            if (Widgets.ButtonText(buttonRect, "Save"))
            {
                SaveEdit();
            }
            
            buttonRect.x += 110f;
            if (Widgets.ButtonText(buttonRect, "Cancel"))
            {
                editMode = false;
            }
        }

        private void CreateNewEntry()
        {
            editMode = true;
            editTag = "New Tag";
            editContent = "";
            editImportance = 0.5f;
            editKeywords = ""; // Clear keyword field when creating new entry
            selectedEntry = null;
        }

        private void StartEdit(CommonKnowledgeEntry entry)
        {
            editMode = true;
            editTag = entry.tag;
            editContent = entry.content;
            editImportance = entry.importance;
            editKeywords = string.Join(", ", entry.keywords); // Fill keyword field when editing
        }

        private void SaveEdit()
        {
            if (string.IsNullOrEmpty(editContent))
            {
                Messages.Message("Content cannot be empty", MessageTypeDefOf.RejectInput, false);
                return;
            }

            if (selectedEntry != null)
            {
                // Edit existing entry
                selectedEntry.tag = editTag;
                selectedEntry.content = editContent;
                selectedEntry.importance = editImportance;
                
                // Handle keywords (optional feature)
                if (!string.IsNullOrWhiteSpace(editKeywords))
                {
                    // Use user input keywords
                    selectedEntry.keywords = editKeywords
                        .Split(',')
                        .Select(k => k.Trim())
                        .Where(k => !string.IsNullOrEmpty(k))
                        .ToList();
                }
                else
                {
                    // Do not auto extract, keep empty
                    selectedEntry.keywords.Clear();
                }
                
                // Clear tag cache, force re-parse
                selectedEntry.GetTags();
            }
            else
            {
                // Create new entry
                var newEntry = new CommonKnowledgeEntry(editTag, editContent);
                newEntry.importance = editImportance;
                
                // Handle keywords (optional feature)
                if (!string.IsNullOrWhiteSpace(editKeywords))
                {
                    newEntry.keywords = editKeywords
                        .Split(',')
                        .Select(k => k.Trim())
                        .Where(k => !string.IsNullOrEmpty(k))
                        .ToList();
                }
                
                library.AddEntry(newEntry);
                selectedEntry = newEntry;
            }

            editMode = false;
            Messages.Message("Saved successfully", MessageTypeDefOf.PositiveEvent, false);
        }

        private void DeleteSelectedEntry()
        {
            if (selectedEntry == null)
                return;

            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "Are you sure you want to delete this entry?",
                delegate
                {
                    library.RemoveEntry(selectedEntry);
                    selectedEntry = null;
                    Messages.Message("Deleted", MessageTypeDefOf.TaskCompletion, false);
                }
            ));
        }

        private void ClearAllEntries()
        {
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                $"Are you sure you want to clear all {library.Entries.Count} entries? This action cannot be undone!",
                delegate
                {
                    library.Clear();
                    selectedEntry = null;
                    Messages.Message("Knowledge base cleared", MessageTypeDefOf.TaskCompletion, false);
                }
            ));
        }

        private void ShowImportDialog()
        {
            Dialog_TextInput dialog = new Dialog_TextInput(
                "Import Knowledge",
                "Please enter or paste knowledge text\nFormat: [Tag]Content\nOne entry per line",
                "",
                delegate(string text)
                {
                    int count = library.ImportFromText(text, false);
                    Messages.Message($"Successfully imported {count} entries", MessageTypeDefOf.PositiveEvent, false);
                },
                null,
                multiline: true
            );
            
            Find.WindowStack.Add(dialog);
        }

        private void ExportToFile()
        {
            try
            {
                string exportText = library.ExportToText();
                
                if (string.IsNullOrEmpty(exportText))
                {
                    Messages.Message("No content to export", MessageTypeDefOf.RejectInput, false);
                    return;
                }

                // Save to file
                string fileName = $"CommonKnowledge_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
                string filePath = Path.Combine(GenFilePaths.SaveDataFolderPath, fileName);
                
                File.WriteAllText(filePath, exportText);
                
                Messages.Message($"Exported to: {filePath}", MessageTypeDefOf.PositiveEvent, false);
                Application.OpenURL(GenFilePaths.SaveDataFolderPath);
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to export knowledge base: {ex}");
                Messages.Message("Export failed: " + ex.Message, MessageTypeDefOf.RejectInput, false);
            }
        }
    }

    /// <summary>
    /// Simple text input dialog
    /// </summary>
    public class Dialog_TextInput : Window
    {
        private string title;
        private string description;
        private string text;
        private Action<string> onAccept;
        private Action onCancel;
        private bool multiline;

        public override Vector2 InitialSize => new Vector2(600f, multiline ? 500f : 250f);

        public Dialog_TextInput(string title, string description, string initialText, Action<string> onAccept, Action onCancel = null, bool multiline = false)
        {
            this.title = title;
            this.description = description;
            this.text = initialText ?? "";
            this.onAccept = onAccept;
            this.onCancel = onCancel;
            this.multiline = multiline;
            
            this.doCloseX = true;
            this.closeOnClickedOutside = false;
            this.absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 35f), title);
            Text.Font = GameFont.Small;

            float y = 40f;
            
            if (!string.IsNullOrEmpty(description))
            {
                float descHeight = Text.CalcHeight(description, inRect.width);
                Widgets.Label(new Rect(0f, y, inRect.width, descHeight), description);
                y += descHeight + 10f;
            }

            // Text input area
            Rect textRect = new Rect(0f, y, inRect.width, inRect.height - y - 50f);
            if (multiline)
            {
                text = Widgets.TextArea(textRect, text);
            }
            else
            {
                text = Widgets.TextField(textRect, text);
            }

            // Buttons
            Rect buttonRect = new Rect(inRect.width - 220f, inRect.height - 40f, 100f, 35f);
            if (Widgets.ButtonText(buttonRect, "OK"))
            {
                onAccept?.Invoke(text);
                Close();
            }

            buttonRect.x += 110f;
            if (Widgets.ButtonText(buttonRect, "Cancel"))
            {
                onCancel?.Invoke();
                Close();
            }
        }
    }
}
