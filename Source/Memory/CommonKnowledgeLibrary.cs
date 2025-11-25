using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Verse;

namespace RimTalk.Memory
{
    /// <summary>
    /// Common Knowledge Entry
    /// </summary>
    public class CommonKnowledgeEntry : IExposable
    {
        public string id;
        public string tag;          // Tag (supports multiple, separated by comma)
        public string content;      // Content (for injection)
        public float importance;    // Importance
        public List<string> keywords; // Keywords (optional, user set, not exported/imported)
        public bool isEnabled;      // Is enabled
        
        private List<string> cachedTags; // Cache for split tag list

        public CommonKnowledgeEntry()
        {
            id = "ck-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            keywords = new List<string>();
            isEnabled = true;
            importance = 0.5f;
        }

        public CommonKnowledgeEntry(string tag, string content) : this()
        {
            this.tag = tag;
            this.content = content;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id");
            Scribe_Values.Look(ref tag, "tag");
            Scribe_Values.Look(ref content, "content");
            Scribe_Values.Look(ref importance, "importance", 0.5f);
            Scribe_Values.Look(ref isEnabled, "isEnabled", true);
            Scribe_Collections.Look(ref keywords, "keywords", LookMode.Value);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (keywords == null) keywords = new List<string>();
                cachedTags = null; // Clear cache, force re-parse
            }
        }

        /// <summary>
        /// Get tag list (supports comma separation)
        /// </summary>
        public List<string> GetTags()
        {
            if (cachedTags != null)
                return cachedTags;
            
            if (string.IsNullOrEmpty(tag))
            {
                cachedTags = new List<string>();
                return cachedTags;
            }
            
            // Split tags (supports comma, Chinese comma, semicolon)
            cachedTags = tag.Split(new[] { ',', '，', '、', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim())
                .Where(t => !string.IsNullOrEmpty(t))
                .ToList();
            
            return cachedTags;
        }

        /// <summary>
        /// Calculate relevance score with context (tag match + content match)
        /// </summary>
        public float CalculateRelevanceScore(List<string> contextKeywords)
        {
            if (!isEnabled)
                return 0f;

            // Base score: based on importance
            float baseScore = importance * KnowledgeWeights.BaseScore;

            // If no context, return base score
            if (contextKeywords == null || contextKeywords.Count == 0)
                return baseScore;

            // 1. Tag match (rough classification)
            var tags = GetTags();
            int tagMatchCount = 0;
            
            if (tags.Count > 0)
            {
                foreach (var tag in tags)
                {
                    foreach (var keyword in contextKeywords)
                    {
                        // Tag and keyword mutually contain, counted as match
                        if (tag.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            keyword.IndexOf(tag, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            tagMatchCount++;
                            break; // Each tag matches at most once
                        }
                    }
                }
            }

            // 2. Content match (exact match)
            int contentMatchCount = 0;
            if (!string.IsNullOrEmpty(content))
            {
                foreach (var keyword in contextKeywords)
                {
                    // Directly find keyword in content
                    if (content.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        contentMatchCount++;
                    }
                }
            }

            // Calculate match rate and match score
            float tagMatchRate = tags.Count > 0 ? (float)tagMatchCount / tags.Count : 0f;
            float contentMatchScore = Math.Min(contentMatchCount * 0.05f, 0.5f); // Each match +0.05, max 0.5

            // Comprehensive score
            float tagPart = tagMatchRate * importance * KnowledgeWeights.TagWeight;
            float contentPart = contentMatchScore * importance;
            float totalScore = baseScore + tagPart + contentPart;

            return totalScore;
        }
        
        /// <summary>
        /// Calculate relevance score with details (for debug)
        /// </summary>
        public KnowledgeScoreDetail CalculateRelevanceScoreWithDetails(List<string> contextKeywords)
        {
            var detail = new KnowledgeScoreDetail
            {
                Entry = this,
                IsEnabled = isEnabled
            };

            if (!isEnabled)
            {
                detail.TotalScore = 0f;
                detail.FailReason = "Knowledge disabled";
                return detail;
            }

            // Base score
            float baseScore = importance * KnowledgeWeights.BaseScore;
            detail.ImportanceScore = importance;

            if (contextKeywords == null || contextKeywords.Count == 0)
            {
                detail.TotalScore = baseScore;
                detail.FailReason = "No context keywords";
                return detail;
            }

            // 1. Tag match
            var tags = GetTags();
            var matchedTags = new List<string>();
            
            if (tags.Count > 0)
            {
                foreach (var tag in tags)
                {
                    foreach (var keyword in contextKeywords)
                    {
                        if (tag.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            keyword.IndexOf(tag, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            matchedTags.Add($"{tag}←→{keyword}");
                            break;
                        }
                    }
                }
            }

            float tagMatchRate = tags.Count > 0 ? (float)matchedTags.Count / tags.Count : 0f;
            detail.MatchedTags = matchedTags;
            detail.TagScore = tagMatchRate;

            // 2. Content match
            var matchedKeywords = new List<string>();
            if (!string.IsNullOrEmpty(content))
            {
                foreach (var keyword in contextKeywords)
                {
                    if (content.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        matchedKeywords.Add(keyword);
                    }
                }
            }

            float contentMatchScore = Math.Min(matchedKeywords.Count * 0.05f, 0.5f);
            detail.MatchedKeywords = matchedKeywords;
            detail.KeywordMatchCount = matchedKeywords.Count;

            // Comprehensive score
            float tagPart = tagMatchRate * importance * KnowledgeWeights.TagWeight;
            float contentPart = contentMatchScore * importance;
            float totalScore = baseScore + tagPart + contentPart;
            
            detail.TotalScore = totalScore;
            detail.JaccardScore = 0f; // Not used anymore
            
            if (matchedTags.Count == 0 && matchedKeywords.Count == 0)
            {
                detail.FailReason = $"Tags '{string.Join(",", tags)}' and content not matched";
            }
            else if (matchedTags.Count == 0)
            {
                detail.FailReason = $"Only content matched ({matchedKeywords.Count} keywords)";
            }
            else if (matchedKeywords.Count == 0)
            {
                detail.FailReason = $"Only tags matched ({matchedTags.Count}/{tags.Count})";
            }
            
            return detail;
        }
        
        /// <summary>
        /// Format for export (includes importance)
        /// Format: [Tag|Importance]Content
        /// Example: [Rule|0.9]Reply within 80 characters
        /// </summary>
        public string FormatForExport()
        {
            return $"[{tag}|{importance:F2}]{content}";
        }

        public override string ToString()
        {
            return FormatForExport();
        }
    }

    /// <summary>
    /// Common Knowledge Library Manager
    /// </summary>
    public class CommonKnowledgeLibrary : IExposable
    {
        private List<CommonKnowledgeEntry> entries = new List<CommonKnowledgeEntry>();

        public List<CommonKnowledgeEntry> Entries => entries;

        public void ExposeData()
        {
            Scribe_Collections.Look(ref entries, "commonKnowledge", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (entries == null) entries = new List<CommonKnowledgeEntry>();
            }
        }

        /// <summary>
        /// Add knowledge
        /// </summary>
        public void AddEntry(string tag, string content)
        {
            var entry = new CommonKnowledgeEntry(tag, content);
            entries.Add(entry);
        }

        /// <summary>
        /// Add knowledge
        /// </summary>
        public void AddEntry(CommonKnowledgeEntry entry)
        {
            if (entry != null && !entries.Contains(entry))
            {
                entries.Add(entry);
            }
        }

        /// <summary>
        /// Remove knowledge
        /// </summary>
        public void RemoveEntry(CommonKnowledgeEntry entry)
        {
            entries.Remove(entry);
        }

        /// <summary>
        /// Clear knowledge base
        /// </summary>
        public void Clear()
        {
            entries.Clear();
        }

        /// <summary>
        /// Import knowledge from text
        /// Format: [Tag]Content\n[Tag]Content
        /// </summary>
        public int ImportFromText(string text, bool clearExisting = false)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            if (clearExisting)
                entries.Clear();

            int importCount = 0;
            var lines = text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                string trimmedLine = line.Trim();
                if (string.IsNullOrEmpty(trimmedLine))
                    continue;

                // Parse format: [Tag]Content
                var entry = ParseLine(trimmedLine);
                if (entry != null)
                {
                    entries.Add(entry);
                    importCount++;
                }
            }

            return importCount;
        }

        /// <summary>
        /// Parse single line of text
        /// Supported formats:
        /// 1. [Tag|Importance]Content  -> New format, with importance
        /// 2. [Tag]Content             -> Old format, default importance 0.5
        /// 3. Plain text               -> Default tag "General", importance 0.5
        /// </summary>
        private CommonKnowledgeEntry ParseLine(string line)
        {
            if (string.IsNullOrEmpty(line))
                return null;

            // Find [Tag]
            int tagStart = line.IndexOf('[');
            int tagEnd = line.IndexOf(']');

            if (tagStart == -1 || tagEnd == -1 || tagEnd <= tagStart)
            {
                // No tag, whole line as content, default importance 0.5
                return new CommonKnowledgeEntry("General", line) { importance = 0.5f };
            }

            // Extract tag part
            string tagPart = line.Substring(tagStart + 1, tagEnd - tagStart - 1).Trim();
            string content = line.Substring(tagEnd + 1).Trim();

            if (string.IsNullOrEmpty(content))
                return null;

            // Parse tag and importance
            string tag;
            float importance = 0.5f; // Default importance

            // Check for importance (format: Tag|0.8)
            int pipeIndex = tagPart.IndexOf('|');
            if (pipeIndex > 0)
            {
                tag = tagPart.Substring(0, pipeIndex).Trim();
                string importanceStr = tagPart.Substring(pipeIndex + 1).Trim();
                
                // Try to parse importance
                if (!float.TryParse(importanceStr, out importance))
                {
                    importance = 0.5f; // Parse failed, use default
                    Log.Warning($"[CommonKnowledge] Failed to parse importance '{importanceStr}' in line: {line.Substring(0, Math.Min(50, line.Length))}");
                }
                
                // Clamp importance [0, 1]
                importance = Math.Max(0f, Math.Min(1f, importance));
            }
            else
            {
                // Old format, no importance
                tag = tagPart;
            }

            return new CommonKnowledgeEntry(tag, content) { importance = importance };
        }

        /// <summary>
        /// Export to text
        /// </summary>
        public string ExportToText()
        {
            var sb = new StringBuilder();

            foreach (var entry in entries)
            {
                if (entry != null)
                {
                    sb.AppendLine(entry.FormatForExport());
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Dynamically inject knowledge into prompt
        /// </summary>
        public string InjectKnowledge(string context, int maxEntries = 5)
        {
            return InjectKnowledgeWithDetails(context, maxEntries, out _);
        }

        /// <summary>
        /// Dynamically inject knowledge (with detailed score info) - for preview
        /// Enhanced: supports pawn keyword injection
        /// </summary>
        public string InjectKnowledgeWithDetails(string context, int maxEntries, out List<KnowledgeScore> scores, Verse.Pawn currentPawn = null, Verse.Pawn targetPawn = null)
        {
            return InjectKnowledgeWithDetails(context, maxEntries, out scores, out _, currentPawn, targetPawn);
        }
        
        /// <summary>
        /// Dynamically inject knowledge (with detailed score and keyword info) - for previewer
        /// </summary>
        public string InjectKnowledgeWithDetails(string context, int maxEntries, out List<KnowledgeScore> scores, out KeywordExtractionInfo keywordInfo, Verse.Pawn currentPawn = null, Verse.Pawn targetPawn = null)
        {
            return InjectKnowledgeWithDetails(context, maxEntries, out scores, out _, out keywordInfo, currentPawn, targetPawn);
        }
        
        /// <summary>
        /// Dynamically inject knowledge (full version - with all debug info)
        /// Supports dual pawn keyword extraction: current pawn + interaction target
        /// </summary>
        public string InjectKnowledgeWithDetails(string context, int maxEntries, out List<KnowledgeScore> scores, out List<KnowledgeScoreDetail> allScores, out KeywordExtractionInfo keywordInfo, Verse.Pawn currentPawn = null, Verse.Pawn targetPawn = null)
        {
            scores = new List<KnowledgeScore>();
            allScores = new List<KnowledgeScoreDetail>();
            keywordInfo = new KeywordExtractionInfo();

            if (entries.Count == 0)
                return string.Empty;

            // Extract context keywords
            List<string> contextKeywords = ExtractContextKeywords(context);
            keywordInfo.ContextKeywords = new List<string>(contextKeywords);
            
            int totalPawnKeywords = 0;
            
            // Add current pawn keywords
            if (currentPawn != null)
            {
                int beforeCount = contextKeywords.Count;
                
                if (Prefs.DevMode)
                {
                    Log.Message($"[Knowledge] Extracting keywords for current pawn: {currentPawn.LabelShort}");
                }
                
                keywordInfo.PawnInfo = ExtractPawnKeywordsWithDetails(contextKeywords, currentPawn);
                totalPawnKeywords += contextKeywords.Count - beforeCount;
            }
            
            // Add target pawn keywords (if exists)
            if (targetPawn != null && targetPawn != currentPawn)
            {
                int beforeCount = contextKeywords.Count;
                
                if (Prefs.DevMode)
                {
                    Log.Message($"[Knowledge] Extracting keywords for target pawn: {targetPawn.LabelShort}");
                }
                
                // Extract target keywords, but do not record to PawnInfo (avoid confusion)
                ExtractPawnKeywordsWithDetails(contextKeywords, targetPawn);
                totalPawnKeywords += contextKeywords.Count - beforeCount;
                
                if (Prefs.DevMode)
                {
                    Log.Message($"[Knowledge] Extracted {contextKeywords.Count - beforeCount} keywords from target: {targetPawn.LabelShort}");
                }
            }
            
            keywordInfo.TotalKeywords = contextKeywords.Count;
            keywordInfo.PawnKeywordsCount = totalPawnKeywords;

            // Get threshold setting
            float threshold = RimTalk.MemoryPatch.RimTalkMemoryPatchMod.Settings?.knowledgeScoreThreshold ?? 0.1f;

            // Calculate relevance score for each knowledge (including detailed info)
            allScores = entries
                .Where(e => e.isEnabled)
                .Select(e => e.CalculateRelevanceScoreWithDetails(contextKeywords))
                .OrderByDescending(se => se.TotalScore)
                .ToList();
            
            // Filter and get top N
            var scoredEntries = allScores
                .Where(se => se.TotalScore >= threshold)
                .Take(maxEntries)
                .Select(detail => new KnowledgeScore
                {
                    Entry = detail.Entry,
                    Score = detail.TotalScore
                })
                .ToList();

            scores = scoredEntries;

            // If no knowledge meets threshold, return null
            if (scoredEntries.Count == 0)
            {
                if (Prefs.DevMode)
                {
                    Log.Message($"[Knowledge Injection] No knowledge met threshold ({threshold:F2}), returning null");
                }
                return null;
            }

            // Format as concise system rule
            var sb = new StringBuilder();

            int index = 1;
            foreach (var scored in scoredEntries)
            {
                var entry = scored.Entry;
                sb.AppendLine($"{index}. [{entry.tag}] {entry.content}");
                index++;
            }

            return sb.ToString();
        }
        
        /// <summary>
        /// Extract pawn keywords (with details) - for debug preview
        /// </summary>
        private PawnKeywordInfo ExtractPawnKeywordsWithDetails(List<string> keywords, Verse.Pawn pawn)
        {
            var info = new PawnKeywordInfo
            {
                PawnName = pawn.LabelShort
            };
            
            if (pawn == null || keywords == null)
                return info;

            try
            {
                // 1. Name
                if (!string.IsNullOrEmpty(pawn.Name?.ToStringShort))
                {
                    var name = pawn.Name.ToStringShort;
                    keywords.Add(name);
                    info.NameKeywords.Add(name);
                }

                // 2. Age group
                var ageLabel = GetAgeLabel(pawn);
                if (!string.IsNullOrEmpty(ageLabel))
                {
                    keywords.Add(ageLabel);
                    info.AgeKeywords.Add(ageLabel);
                }
                
                if (pawn.RaceProps != null && pawn.RaceProps.Humanlike)
                {
                    float ageYears = pawn.ageTracker.AgeBiologicalYearsFloat;
                    
                    if (ageYears < 3f)
                    {
                        AddAndRecord("Baby", keywords, info.AgeKeywords);
                        AddAndRecord("Infant", keywords, info.AgeKeywords);
                    }
                    else if (ageYears < 13f)
                    {
                        AddAndRecord("Child", keywords, info.AgeKeywords);
                    }
                    else if (ageYears < 18f)
                    {
                        AddAndRecord("Teenager", keywords, info.AgeKeywords);
                    }
                    else
                    {
                        AddAndRecord("Adult", keywords, info.AgeKeywords);
                    }
                }

                // 3. Gender
                if (pawn.gender != null)
                {
                    var genderLabel = pawn.gender.GetLabel();
                    keywords.Add(genderLabel);
                    info.GenderKeywords.Add(genderLabel);
                }

                // 4. Race
                if (pawn.def != null)
                {
                    keywords.Add(pawn.def.label);
                    info.RaceKeywords.Add(pawn.def.label);
                }

                // 5. Traits
                if (pawn.story?.traits != null)
                {
                    foreach (var trait in pawn.story.traits.allTraits)
                    {
                        if (trait?.def?.label != null)
                        {
                            keywords.Add(trait.def.label);
                            info.TraitKeywords.Add(trait.def.label);
                        }
                    }
                }
                
                // 6. Skills
                if (pawn.skills != null)
                {
                    foreach (var skillRecord in pawn.skills.skills)
                    {
                        if (skillRecord.TotallyDisabled)
                            continue;
                        
                        if (skillRecord.def?.label != null)
                        {
                            keywords.Add(skillRecord.def.label);
                            info.SkillKeywords.Add(skillRecord.def.label);
                            
                            // Add skill+level combo
                            int level = skillRecord.Level;
                            string skillWithLevel = $"{skillRecord.def.label} Lv{level}";
                            keywords.Add(skillWithLevel);
                            info.SkillKeywords.Add(skillWithLevel);
                            
                            // Add level number
                            keywords.Add($"Lv{level}");
                            info.SkillLevelKeywords.Add($"Lv{level}");
                        }
                        
                        int level2 = skillRecord.Level;
                        if (level2 >= 15)
                        {
                            AddAndRecord("Expert", keywords, info.SkillLevelKeywords);
                            AddAndRecord("Master", keywords, info.SkillLevelKeywords);
                        }
                        else if (level2 >= 10)
                        {
                            AddAndRecord("Proficient", keywords, info.SkillLevelKeywords);
                            AddAndRecord("Master", keywords, info.SkillLevelKeywords);
                        }
                        else if (level2 >= 6)
                        {
                            AddAndRecord("Good", keywords, info.SkillLevelKeywords);
                        }
                        else if (level2 >= 3)
                        {
                            AddAndRecord("Basic", keywords, info.SkillLevelKeywords);
                        }
                    }
                }
                
                // 7. Health status
                if (pawn.health != null)
                {
                    if (pawn.health.hediffSet.GetInjuredParts().Any())
                    {
                        AddAndRecord("Injured", keywords, info.HealthKeywords);
                        AddAndRecord("Wound", keywords, info.HealthKeywords);
                    }
                    
                    if (pawn.health.hediffSet.HasNaturallyHealingInjury())
                    {
                        AddAndRecord("Recovering", keywords, info.HealthKeywords);
                    }
                    
                    if (!pawn.health.HasHediffsNeedingTend() && pawn.health.capacities.CapableOf(RimWorld.PawnCapacityDefOf.Moving))
                    {
                        AddAndRecord("Healthy", keywords, info.HealthKeywords);
                        AddAndRecord("Good", keywords, info.HealthKeywords);
                    }
                }
                
                // 8. Relationships
                if (pawn.relations != null)
                {
                    var relatedPawns = pawn.relations.RelatedPawns;
                    foreach (var relatedPawn in relatedPawns.Take(5))
                    {
                        if (!string.IsNullOrEmpty(relatedPawn.Name?.ToStringShort))
                        {
                            var relatedName = relatedPawn.Name.ToStringShort;
                            keywords.Add(relatedName);
                            info.RelationshipKeywords.Add(relatedName);
                        }
                        
                        var directRelations = pawn.relations.DirectRelations.Where(r => r.otherPawn == relatedPawn);
                        foreach (var relation in directRelations.Take(2))
                        {
                            if (relation.def?.label != null)
                            {
                                keywords.Add(relation.def.label);
                                info.RelationshipKeywords.Add(relation.def.label);
                            }
                        }
                    }
                }
                
                // 9. Adulthood backstory
                if (pawn.story?.Adulthood != null)
                {
                    string backstoryTitle = pawn.story.Adulthood.TitleShortFor(pawn.gender);
                    if (!string.IsNullOrEmpty(backstoryTitle))
                    {
                        info.BackstoryKeywords.Add(backstoryTitle);
                        for (int length = 2; length <= 4 && length <= backstoryTitle.Length; length++)
                        {
                            for (int i = 0; i <= backstoryTitle.Length - length; i++)
                            {
                                string word = backstoryTitle.Substring(i, length);
                                if (word.Any(c => char.IsLetterOrDigit(c)))
                                {
                                    AddAndRecord(word, keywords, info.BackstoryKeywords);
                                }
                            }
                        }
                    }
                }
                
                // 10. Childhood backstory
                if (pawn.story?.Childhood != null)
                {
                    string childhoodTitle = pawn.story.Childhood.TitleShortFor(pawn.gender);
                    if (!string.IsNullOrEmpty(childhoodTitle))
                    {
                        info.ChildhoodKeywords.Add(childhoodTitle);
                        for (int length = 2; length <= 4 && length <= childhoodTitle.Length; length++)
                        {
                            for (int i = 0; i <= childhoodTitle.Length - length; i++)
                            {
                                string word = childhoodTitle.Substring(i, length);
                                if (word.Any(c => char.IsLetterOrDigit(c)))
                                {
                                    AddAndRecord(word, keywords, info.ChildhoodKeywords);
                                }
                            }
                        }
                    }
                }

                info.TotalCount = info.NameKeywords.Count + info.AgeKeywords.Count + info.GenderKeywords.Count + 
                                 info.RaceKeywords.Count + info.TraitKeywords.Count + info.SkillKeywords.Count + 
                                 info.SkillLevelKeywords.Count + info.HealthKeywords.Count + 
                                 info.RelationshipKeywords.Count + info.BackstoryKeywords.Count + info.ChildhoodKeywords.Count;
            }
            catch (Exception ex)
            {
                Log.Error($"[Knowledge] Error extracting pawn keywords: {ex.Message}\n{ex.StackTrace}");
            }
            
            return info;
        }
        
        /// <summary>
        /// Add keyword and record (avoid duplicates)
        /// </summary>
        private void AddAndRecord(string keyword, List<string> allKeywords, List<string> categoryKeywords)
        {
            if (!allKeywords.Contains(keyword))
            {
                allKeywords.Add(keyword);
            }
            if (!categoryKeywords.Contains(keyword))
            {
                categoryKeywords.Add(keyword);
            }
        }
        
        /// <summary>
        /// Extract context keywords (simple Chinese word segmentation)
        /// </summary>
        private List<string> ExtractContextKeywords(string text)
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
        /// Get age label
        /// </summary>
        private string GetAgeLabel(Verse.Pawn pawn)
        {
            if (pawn?.ageTracker == null)
                return null;

            float age = pawn.ageTracker.AgeBiologicalYearsFloat;
            
            if (pawn.RaceProps != null && pawn.RaceProps.Humanlike)
            {
                if (age < 3f) return "Infant";
                if (age < 13f) return "Child";
                if (age < 18f) return "Teenager";
                return "Adult";
            }

            return null;
        }
    }

    /// <summary>
    /// Knowledge Score
    /// </summary>
    public class KnowledgeScore
    {
        public CommonKnowledgeEntry Entry;
        public float Score;
    }
    
    /// <summary>
    /// Knowledge Score Details (for debug preview)
    /// </summary>
    public class KnowledgeScoreDetail
    {
        public CommonKnowledgeEntry Entry;
        public bool IsEnabled;
        public float TotalScore;
        public float JaccardScore;
        public float TagScore;
        public float ImportanceScore;
        public int KeywordMatchCount;
        public List<string> MatchedKeywords = new List<string>();
        public List<string> MatchedTags = new List<string>();
        public string FailReason;
    }
    
    /// <summary>
    /// Keyword Extraction Info
    /// </summary>
    public class KeywordExtractionInfo
    {
        public List<string> ContextKeywords = new List<string>();
        public int TotalKeywords;
        public int PawnKeywordsCount;
        public PawnKeywordInfo PawnInfo;
    }
    
    /// <summary>
    /// Pawn Keyword Details
    /// </summary>
    public class PawnKeywordInfo
    {
        public string PawnName;
        public List<string> NameKeywords = new List<string>();
        public List<string> AgeKeywords = new List<string>();
        public List<string> GenderKeywords = new List<string>();
        public List<string> RaceKeywords = new List<string>();
        public List<string> TraitKeywords = new List<string>();
        public List<string> SkillKeywords = new List<string>();
        public List<string> SkillLevelKeywords = new List<string>();
        public List<string> HealthKeywords = new List<string>();
        public List<string> RelationshipKeywords = new List<string>();
        public List<string> BackstoryKeywords = new List<string>();
        public List<string> ChildhoodKeywords = new List<string>();
        public int TotalCount;
    }
    
    /// <summary>
    /// Knowledge Base Score Weights Config
    /// </summary>
    public static class KnowledgeWeights
    {
        public static float BaseScore = 0.05f;          // Base score coefficient (importance * 0.05)
        public static float JaccardWeight = 0.7f;       // Jaccard similarity weight (corresponds to UI "importance")
        public static float TagWeight = 0.3f;           // Tag match weight
        public static float MatchCountBonus = 0.08f;    // Bonus per matched keyword (fixed value)
        public static float KeywordWeight = 0.5f;       // Keyword match weight (optional)
        
        /// <summary>
        /// Load weights from settings
        /// </summary>
        public static void LoadFromSettings(RimTalk.MemoryPatch.RimTalkMemoryPatchSettings settings)
        {
            if (settings == null) return;
            
            BaseScore = settings.knowledgeBaseScore;
            JaccardWeight = settings.knowledgeJaccardWeight;
            TagWeight = settings.knowledgeTagWeight;
            MatchCountBonus = settings.knowledgeMatchBonus;
            
            if (Prefs.DevMode)
            {
                Log.Message($"[Knowledge Weights] Loaded: Base={BaseScore:F2}, Jaccard={JaccardWeight:P0}, Tag={TagWeight:P0}, Bonus={MatchCountBonus:F2}");
            }
        }
        
        /// <summary>
        /// Reset to default values
        /// </summary>
        public static void ResetToDefault()
        {
            BaseScore = 0.05f;
            JaccardWeight = 0.7f;
            TagWeight = 0.3f;
            MatchCountBonus = 0.08f;
        }
    }
}
