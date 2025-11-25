using UnityEngine;
using Verse;
using RimWorld;
using RimTalk.Memory;
using RimTalk.Memory.UI;

namespace RimTalk.MemoryPatch
{
    public class RimTalkMemoryPatchSettings : ModSettings
    {
        // Four-layer memory capacity settings
        public int maxActiveMemories = 6;        // ABM capacity fixed at 6
        public int maxSituationalMemories = 20;  // SCM capacity
        public int maxEventLogMemories = 50;     // ELS capacity
        // CLPA unlimited
        
        // Decay rate settings
        public float scmDecayRate = 0.01f;   // SCM decay rate (1% per hour)
        public float elsDecayRate = 0.005f;  // ELS decay rate (0.5% per hour)
        public float clpaDecayRate = 0.001f; // CLPA decay rate (0.1% per hour)
        
        // Summary settings
        public bool enableDailySummarization = true;  // Enable daily summary
        public int summarizationHour = 0;             // Summary trigger time (game hour)
        public bool useAISummarization = true;        // Use AI summary
        public int maxSummaryLength = 80;             // Max summary length
        
        // CLPA archive settings (belongs to AI summary feature)
        public bool enableAutoArchive = true;         // Enable CLPA auto-archive
        public int archiveIntervalDays = 7;           // Archive interval days (3-30 days)
        public int maxArchiveMemories = 30;           // CLPA max capacity (oldest will be cleaned up if exceeded)

        // === Independent AI config ===
        public bool useRimTalkAIConfig = true;        // Prefer RimTalk AI config (enabled by default)
        public string independentApiKey = "";         // Independent API Key
        public string independentApiUrl = "";         // Independent API URL
        public string independentModel = "gpt-3.5-turbo";  // Independent model
        public string independentProvider = "OpenAI"; // Independent provider (OpenAI/Google)
        
        // UI settings
        public bool enableMemoryUI = true;
        
        // Memory type switches
        public bool enableActionMemory = true;        // Action memory (work, combat)
        public bool enableConversationMemory = true;  // Conversation memory (RimTalk conversation content)
        
        // === Pawn status knowledge auto-generation ===
        public bool enablePawnStatusKnowledge = true;  // Auto-generate new/old member status knowledge

        // === Conversation cache settings ===
        public bool enableConversationCache = true;   // Enable conversation cache
        public int conversationCacheSize = 100;       // Cache size (50-500)
        public int conversationCacheExpireDays = 7;   // Expiry days (1-30)

        // === Dynamic injection settings ===
        public bool useDynamicInjection = true;       // Use dynamic injection (enabled by default)
        public int maxInjectedMemories = 10;          // Max injected memories
        public int maxInjectedKnowledge = 5;          // Max injected knowledge
        
        // Dynamic injection weight config
        public float weightTimeDecay = 0.3f;          // Time decay weight
        public float weightImportance = 0.3f;         // Importance weight
        public float weightKeywordMatch = 0.4f;       // Keyword match weight
        
        // Injection threshold settings
        public float memoryScoreThreshold = 0.15f;    // Memory score threshold (below this will not inject)
        public float knowledgeScoreThreshold = 0.1f;  // Knowledge score threshold (below this will not inject)
        
        // === Knowledge base weight config ===
        public float knowledgeBaseScore = 0.05f;      // Base score coefficient (fixed at 0.05, not configurable in UI)
        public float knowledgeJaccardWeight = 0.7f;   // Jaccard similarity weight
        public float knowledgeTagWeight = 0.3f;       // Tag match weight
        public float knowledgeMatchBonus = 0.08f;     // Bonus per matched keyword (fixed, not configurable in UI)

        // UI foldout states (not saved to file)
        private static bool expandDynamicInjection = true;
        private static bool expandMemoryCapacity = false;
        private static bool expandDecayRates = false;
        private static bool expandSummarization = false;
        private static bool expandAIConfig = false;
        private static bool expandMemoryTypes = false;

        public override void ExposeData()
        {
            base.ExposeData();
            
            // Four-layer memory capacity
            Scribe_Values.Look(ref maxActiveMemories, "fourLayer_maxActiveMemories", 6);
            Scribe_Values.Look(ref maxSituationalMemories, "fourLayer_maxSituationalMemories", 20);
            Scribe_Values.Look(ref maxEventLogMemories, "fourLayer_maxEventLogMemories", 50);
            
            // Decay rates
            Scribe_Values.Look(ref scmDecayRate, "fourLayer_scmDecayRate", 0.01f);
            Scribe_Values.Look(ref elsDecayRate, "fourLayer_elsDecayRate", 0.005f);
            Scribe_Values.Look(ref clpaDecayRate, "fourLayer_clpaDecayRate", 0.001f);
            
            // Summary settings
            Scribe_Values.Look(ref enableDailySummarization, "fourLayer_enableDailySummarization", true);
            Scribe_Values.Look(ref summarizationHour, "fourLayer_summarizationHour", 0);
            Scribe_Values.Look(ref useAISummarization, "fourLayer_useAISummarization", true);
            Scribe_Values.Look(ref maxSummaryLength, "fourLayer_maxSummaryLength", 80);
            
            // CLPA archive settings
            Scribe_Values.Look(ref enableAutoArchive, "fourLayer_enableAutoArchive", true);
            Scribe_Values.Look(ref archiveIntervalDays, "fourLayer_archiveIntervalDays", 7);
            Scribe_Values.Look(ref maxArchiveMemories, "fourLayer_maxArchiveMemories", 30);

        // === Independent AI config ===
        Scribe_Values.Look(ref useRimTalkAIConfig, "ai_useRimTalkConfig", true);
        Scribe_Values.Look(ref independentApiKey, "ai_independentApiKey", "");
        Scribe_Values.Look(ref independentApiUrl, "ai_independentApiUrl", "");
        Scribe_Values.Look(ref independentModel, "ai_independentModel", "gpt-3.5-turbo");
        Scribe_Values.Look(ref independentProvider, "ai_independentProvider", "OpenAI");
        
        // UI settings
        Scribe_Values.Look(ref enableMemoryUI, "memoryPatch_enableMemoryUI", true);
        
        // Memory type switches
        Scribe_Values.Look(ref enableActionMemory, "memoryPatch_enableActionMemory", true);
        Scribe_Values.Look(ref enableConversationMemory, "memoryPatch_enableConversationMemory", true);
        
        // Pawn status knowledge
        Scribe_Values.Look(ref enablePawnStatusKnowledge, "pawnStatus_enablePawnStatusKnowledge", true);

        // Conversation cache settings
        Scribe_Values.Look(ref enableConversationCache, "cache_enableConversationCache", true);
        Scribe_Values.Look(ref conversationCacheSize, "cache_conversationCacheSize", 100);
        Scribe_Values.Look(ref conversationCacheExpireDays, "cache_conversationCacheExpireDays", 7);
        
        // Dynamic injection settings
        Scribe_Values.Look(ref useDynamicInjection, "dynamic_useDynamicInjection", true);
        Scribe_Values.Look(ref maxInjectedMemories, "dynamic_maxInjectedMemories", 10);
        Scribe_Values.Look(ref maxInjectedKnowledge, "dynamic_maxInjectedKnowledge", 5);
        Scribe_Values.Look(ref weightTimeDecay, "dynamic_weightTimeDecay", 0.3f);
        Scribe_Values.Look(ref weightImportance, "dynamic_weightImportance", 0.3f);
        Scribe_Values.Look(ref weightKeywordMatch, "dynamic_weightKeywordMatch", 0.4f);
        Scribe_Values.Look(ref memoryScoreThreshold, "dynamic_memoryScoreThreshold", 0.15f);
        Scribe_Values.Look(ref knowledgeScoreThreshold, "dynamic_knowledgeScoreThreshold", 0.1f);
        
        // Knowledge base weight config
        Scribe_Values.Look(ref knowledgeBaseScore, "knowledge_baseScore", 0.05f);
        Scribe_Values.Look(ref knowledgeJaccardWeight, "knowledge_jaccardWeight", 0.7f);
        Scribe_Values.Look(ref knowledgeTagWeight, "knowledge_tagWeight", 0.3f);
        Scribe_Values.Look(ref knowledgeMatchBonus, "knowledge_matchBonus", 0.08f);
    }

        public void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listingStandard = new Listing_Standard();
            
            // Use scroll view to contain all content
            Rect viewRect = new Rect(0f, 0f, inRect.width - 20f, 1600f);
            Widgets.BeginScrollView(inRect, ref scrollPosition, viewRect);
            listingStandard.Begin(viewRect);

            // === Knowledge base management ===
            Text.Font = GameFont.Medium;
            listingStandard.Label("Common sense library management");
            Text.Font = GameFont.Small;
            
            GUI.color = Color.gray;
            listingStandard.Label("The common sense library can be used to inject general information such as worldview and background knowledge into AI");
            GUI.color = Color.white;
            
            listingStandard.Gap(6f);
            
            Rect knowledgeButtonRect = listingStandard.GetRect(35f);
            if (Widgets.ButtonText(knowledgeButtonRect, "Open common sense library management"))
            {
                OpenCommonKnowledgeDialog();
            }
            
            listingStandard.Gap();
            listingStandard.GapLine();

            // === Dynamic injection settings ===
            DrawCollapsibleSection(
                listingStandard,
                "Dynamic injection system",
                ref expandDynamicInjection,
                () => DrawDynamicInjectionSettings(listingStandard)
            );

            // === Capacity settings ===
            DrawCollapsibleSection(
                listingStandard,
                "Four-layer memory capacity",
                ref expandMemoryCapacity,
                () => DrawMemoryCapacitySettings(listingStandard)
            );

            // === Decay settings ===
            DrawCollapsibleSection(
                listingStandard,
                "Memory attenuation rate",
                ref expandDecayRates,
                () => DrawDecaySettings(listingStandard)
            );

            // === Summary settings ===
            DrawCollapsibleSection(
                listingStandard,
                "AI Automatic summary",
                ref expandSummarization,
                () => DrawSummarizationSettings(listingStandard)
            );

            // === AI config ===
            if (useAISummarization)
            {
                DrawCollapsibleSection(
                    listingStandard,
                    "AI API configuration",
                    ref expandAIConfig,
                    () => DrawAIConfigSettings(listingStandard)
                );
            }

            // === Memory type switches ===
            DrawCollapsibleSection(
                listingStandard,
                "Memory type",
                ref expandMemoryTypes,
                () => DrawMemoryTypesSettings(listingStandard)
            );

            // Debugging tools
            listingStandard.Gap();
            Text.Font = GameFont.Small;
            GUI.color = new Color(1f, 0.9f, 0.7f);
            listingStandard.Label("Debugging tools:");
            GUI.color = Color.white;
            
            Rect previewButtonRect = listingStandard.GetRect(35f);
            if (Widgets.ButtonText(previewButtonRect, "Open the injection content previewer"))
            {
                Find.WindowStack.Add(new RimTalk.Memory.Debug.Dialog_InjectionPreview());
            }
            
            GUI.color = Color.gray;
            listingStandard.Label("View in real time the memories and knowledge to be injected into AI (enter the game required)");
            GUI.color = Color.white;

            listingStandard.End();
            Widgets.EndScrollView();
        }

        /// <summary>
        /// Draw a collapsible settings section
        /// </summary>
        private void DrawCollapsibleSection(Listing_Standard listing, string title, ref bool expanded, System.Action drawContent)
        {
            Rect headerRect = listing.GetRect(30f);
            
            // Draw background
            Widgets.DrawBoxSolid(headerRect, new Color(0.2f, 0.2f, 0.2f, 0.5f));
            
            // Draw title
            Text.Font = GameFont.Medium;
            Rect labelRect = new Rect(headerRect.x + 30f, headerRect.y + 3f, headerRect.width - 30f, headerRect.height);
            Widgets.Label(labelRect, title);
            Text.Font = GameFont.Small;
            
            // Draw expand/collapse icon
            Rect iconRect = new Rect(headerRect.x + 5f, headerRect.y + 7f, 20f, 20f);
            if (Widgets.ButtonImage(iconRect, expanded ? TexButton.Collapse : TexButton.Reveal))
            {
                expanded = !expanded;
            }
            
            listing.Gap(3f);
            
            // If expanded, draw content
            if (expanded)
            {
                listing.Gap(3f);
                drawContent?.Invoke();
                listing.Gap(6f);
            }
            
            listing.GapLine();
        }

        /// <summary>
        /// Draw dynamic injection settings
        /// </summary>
        private void DrawDynamicInjectionSettings(Listing_Standard listing)
        {
            listing.CheckboxLabeled("Enable dynamic memory injection (recommended)", ref useDynamicInjection);
            
            if (useDynamicInjection)
            {
                GUI.color = new Color(0.8f, 1f, 0.8f);
                listing.Label("  Dynamically select the most relevant memories and knowledge based on time, importance, and keyword matching");
                GUI.color = Color.white;
                
                listing.Gap();
                
                // === Injection quantity config ===
                listing.Label($"Max injected memories: {maxInjectedMemories}");
                maxInjectedMemories = (int)listing.Slider(maxInjectedMemories, 1, 20);
                
                listing.Label($"Max injected knowledge: {maxInjectedKnowledge}");
                maxInjectedKnowledge = (int)listing.Slider(maxInjectedKnowledge, 1, 10);
                
                listing.Gap();
                listing.GapLine();
                
                // === Left/right column layout: memory weights | knowledge weights ===
                Rect weightsRect = listing.GetRect(200f);
                float columnWidth = (weightsRect.width - 20f) / 2f;
                
                // Left: memory weight config
                Rect leftColumn = new Rect(weightsRect.x, weightsRect.y, columnWidth, weightsRect.height);
                DrawMemoryWeightsColumn(leftColumn);
                
                // Right: knowledge weight config
                Rect rightColumn = new Rect(weightsRect.x + columnWidth + 20f, weightsRect.y, columnWidth, weightsRect.height);
                DrawKnowledgeWeightsColumn(rightColumn);
                
                // Apply weights to system
                DynamicMemoryInjection.Weights.TimeDecay = weightTimeDecay;
                DynamicMemoryInjection.Weights.Importance = weightImportance;
                DynamicMemoryInjection.Weights.KeywordMatch = weightKeywordMatch;
                RimTalk.Memory.KnowledgeWeights.LoadFromSettings(this);
            }
            else
            {
                GUI.color = Color.yellow;
                listing.Label("  Will use static injection (by hierarchy order)");
                GUI.color = Color.white;
            }
            
            listing.Gap();
            
            // === Score threshold config ===
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(1f, 1f, 0.8f);
            listing.Label("Score threshold (below this will not inject):");
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            
            listing.Label($"  Memory score threshold: {memoryScoreThreshold:P0}");
            memoryScoreThreshold = listing.Slider(memoryScoreThreshold, 0f, 1f);
            
            listing.Label($"  Knowledge score threshold: {knowledgeScoreThreshold:P0}");
            knowledgeScoreThreshold = listing.Slider(knowledgeScoreThreshold, 0f, 1f);
        }
        
        /// <summary>
        /// Draw memory weight config column
        /// </summary>
        private void DrawMemoryWeightsColumn(Rect rect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(rect);
            
            // Title
            Text.Font = GameFont.Small;
            GUI.color = new Color(0.8f, 0.9f, 1f);
            listing.Label("📝 Memory weights");
            GUI.color = Color.white;
            Text.Font = GameFont.Tiny;
            
            listing.Gap(3f);
            
            // Time weight
            listing.Label($"Time decay: {weightTimeDecay:P0}");
            weightTimeDecay = listing.Slider(weightTimeDecay, 0f, 1f);
            
            // Importance
            listing.Label($"Importance: {weightImportance:P0}");
            weightImportance = listing.Slider(weightImportance, 0f, 1f);
            
            // Keyword match
            listing.Label($"Keyword match: {weightKeywordMatch:P0}");
            weightKeywordMatch = listing.Slider(weightKeywordMatch, 0f, 1f);
            
            Text.Font = GameFont.Small;
            listing.End();
        }
        
        /// <summary>
        /// Draw knowledge weight config column
        /// </summary>
        private void DrawKnowledgeWeightsColumn(Rect rect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(rect);
            
            // Title
            Text.Font = GameFont.Small;
            GUI.color = new Color(1f, 1f, 0.8f);
            listing.Label("📘 Knowledge weights");
            GUI.color = Color.white;
            Text.Font = GameFont.Tiny;
            
            listing.Gap(3f);
            
            // Tag weight
            listing.Label($"Tag match: {knowledgeTagWeight:P0}");
            knowledgeTagWeight = listing.Slider(knowledgeTagWeight, 0f, 1f);
            
            // Importance (uses Jaccard weight, but shown as 'Importance')
            listing.Label($"Importance: {knowledgeJaccardWeight:P0}");
            knowledgeJaccardWeight = listing.Slider(knowledgeJaccardWeight, 0f, 1f);
            
            // Keyword match (hidden, uses fixed value)
            GUI.color = Color.gray;
            listing.Label($"Keyword match: Auto");
            GUI.color = Color.white;
            
            Text.Font = GameFont.Small;
            listing.End();
        }
        
        /// <summary>
        /// Draw memory capacity settings
        /// </summary>
        private void DrawMemoryCapacitySettings(Listing_Standard listing)
        {
            GUI.color = Color.gray;
            listing.Label($"ABM (ultra-short term): 6 items (fixed, not adjustable)");
            GUI.color = Color.white;
            
            listing.Label($"SCM (short term): {maxSituationalMemories} items");
            maxSituationalMemories = (int)listing.Slider(maxSituationalMemories, 10, 50);
            
            listing.Label($"ELS (mid term): {maxEventLogMemories} items");
            maxEventLogMemories = (int)listing.Slider(maxEventLogMemories, 20, 100);
            
            GUI.color = Color.gray;
            listing.Label("CLPA (long term): unlimited");
            GUI.color = Color.white;
        }

        /// <summary>
        /// Draw decay rate settings
        /// </summary>
        private void DrawDecaySettings(Listing_Standard listing)
        {
            listing.Label($"SCM (per hour): {scmDecayRate:P1}");
            scmDecayRate = listing.Slider(scmDecayRate, 0.001f, 0.05f);
            
            listing.Label($"ELS (per hour): {elsDecayRate:P1}");
            elsDecayRate = listing.Slider(elsDecayRate, 0.0005f, 0.02f);
            
            listing.Label($"CLPA (per hour): {clpaDecayRate:P1}");
            clpaDecayRate = listing.Slider(clpaDecayRate, 0.0001f, 0.01f);
        }

        /// <summary>
        /// Draw summary settings
        /// </summary>
        private void DrawSummarizationSettings(Listing_Standard listing)
        {
            listing.CheckboxLabeled("Enable ELS summarization (SCM → ELS)", ref enableDailySummarization);
            
            if (enableDailySummarization)
            {
                GUI.color = new Color(0.8f, 0.8f, 1f);
                listing.Label($"  Trigger time: every day at {summarizationHour}:00 (game time)");
                GUI.color = Color.white;
                summarizationHour = (int)listing.Slider(summarizationHour, 0, 23);
            }
            
            listing.Gap();
            listing.Label($"Max summary length: {maxSummaryLength} characters");
            maxSummaryLength = (int)listing.Slider(maxSummaryLength, 50, 200);

            listing.Gap();
            // CLPA archive settings
            listing.CheckboxLabeled("Enable CLPA auto-archive", ref enableAutoArchive);
            
            if (enableAutoArchive)
            {
                GUI.color = new Color(0.8f, 1f, 0.8f);
                listing.Label($"  Archive interval: every {archiveIntervalDays} days");
                GUI.color = Color.white;
                archiveIntervalDays = (int)listing.Slider(archiveIntervalDays, 3, 30);
            }
        }

        /// <summary>
        /// Draw AI config settings
        /// </summary>
        private void DrawAIConfigSettings(Listing_Standard listing)
        {
            listing.CheckboxLabeled("Prefer RimTalk AI config", ref useRimTalkAIConfig);
            
            GUI.color = Color.gray;
            if (useRimTalkAIConfig)
            {
                listing.Label("  Will try to read RimTalk Mod's API config");
                listing.Label("  If RimTalk is not installed or not configured, will use the independent config below");
            }
            else
            {
                listing.Label("  Will use the independent config below, not relying on RimTalk");
            }
            GUI.color = Color.white;
            
            listing.Gap();
            
            // Independent config area
            GUI.color = new Color(1f, 1f, 0.8f);
            listing.Label("=== Independent AI config ===");
            GUI.color = Color.white;
            
            listing.Label("Provider:");
            Rect providerRect = listing.GetRect(30f);
            float buttonWidth = providerRect.width / 3f;
            
            // OpenAI
            if (Widgets.ButtonText(new Rect(providerRect.x, providerRect.y, buttonWidth - 3f, providerRect.height), 
                independentProvider == "OpenAI" ? "OpenAI ✓" : "OpenAI"))
            {
                independentProvider = "OpenAI";
                independentApiUrl = "https://api.openai.com/v1/chat/completions";
                independentModel = "gpt-3.5-turbo";
            }
            
            // DeepSeek
            if (Widgets.ButtonText(new Rect(providerRect.x + buttonWidth + 2f, providerRect.y, buttonWidth - 3f, providerRect.height), 
                independentProvider == "DeepSeek" ? "DeepSeek ✓" : "DeepSeek"))
            {
                independentProvider = "DeepSeek";
                independentApiUrl = "https://api.deepseek.com/v1/chat/completions";
                independentModel = "deepseek-chat";
            }
            
            // Google
            if (Widgets.ButtonText(new Rect(providerRect.x + buttonWidth * 2 + 4f, providerRect.y, buttonWidth - 3f, providerRect.height), 
                independentProvider == "Google" ? "Google ✓" : "Google"))
            {
                independentProvider = "Google";
                independentApiUrl = "https://generativelanguage.googleapis.com/v1beta/models/";
                independentModel = "gemini-pro";
            }
            
            listing.Gap();
            
            listing.Label("API Key:");
            independentApiKey = listing.TextEntry(independentApiKey);
            
            listing.Gap();
            
            listing.Label("API URL:");
            independentApiUrl = listing.TextEntry(independentApiUrl);
            
            listing.Gap();
            
            listing.Label("Model name:");
            independentModel = listing.TextEntry(independentModel);
            
            GUI.color = Color.gray;
            listing.Label($"  OpenAI: gpt-3.5-turbo, gpt-4, gpt-4-turbo");
            listing.Label($"  DeepSeek: deepseek-chat, deepseek-coder");
            listing.Label($"  Google: gemini-pro, gemini-1.5-flash");
            GUI.color = Color.white;
        }

        /// <summary>
        /// Draw memory type settings
        /// </summary>
        private void DrawMemoryTypesSettings(Listing_Standard listing)
        {
            listing.CheckboxLabeled("Action memory (work, combat)", ref enableActionMemory);
            listing.CheckboxLabeled("Conversation memory (RimTalk conversation)", ref enableConversationMemory);
            
            listing.Gap();
            listing.GapLine();
            
            listing.CheckboxLabeled("Auto-generate new/old member status knowledge", ref enablePawnStatusKnowledge);
            
            if (enablePawnStatusKnowledge)
            {
                GUI.color = new Color(0.8f, 1f, 0.8f);
                listing.Label("  Automatically generate status knowledge based on colonist join time");
                listing.Label("  E.g.: Alice joined as a new member 3 days ago and is not familiar with colony history");
                GUI.color = Color.white;
            }
            else
            {
                GUI.color = Color.gray;
                listing.Label("  If disabled, new members may incorrectly talk about events they did not experience");
                GUI.color = Color.white;
            }
        }
        
        private void OpenCommonKnowledgeDialog()
        {
            if (Current.Game == null)
            {
                Messages.Message("You need to enter the game to manage the common sense library", MessageTypeDefOf.RejectInput, false);
                return;
            }

            var memoryManager = Find.World.GetComponent<MemoryManager>();
            if (memoryManager == null)
            {
                Messages.Message("Cannot find memory manager", MessageTypeDefOf.RejectInput, false);
                return;
            }

            Find.WindowStack.Add(new Dialog_CommonKnowledge(memoryManager.CommonKnowledge));
        }
        
        private static Vector2 scrollPosition = Vector2.zero;
    }
}
