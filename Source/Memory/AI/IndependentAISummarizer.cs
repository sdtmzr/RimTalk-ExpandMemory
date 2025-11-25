using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Verse;
using UnityEngine;

namespace RimTalk.Memory.AI
{
    public static class IndependentAISummarizer
    {
        private static bool isInitialized = false;
        private static string apiKey, apiUrl, model, provider;
        private static readonly Dictionary<string, string> completedSummaries = new Dictionary<string, string>();
        private static readonly HashSet<string> pendingSummaries = new HashSet<string>();
        private static readonly Dictionary<string, List<Action<string>>> callbackMap = new Dictionary<string, List<Action<string>>>();
        private static readonly Queue<Action> mainThreadActions = new Queue<Action>();

        public static string ComputeCacheKey(Pawn pawn, List<MemoryEntry> memories)
        {
            var ids = memories.Select(m => m.id ?? m.content.GetHashCode().ToString()).ToArray();
            string joinedIds = string.Join("|", ids);
            return $"{pawn.ThingID}_{memories.Count}_{joinedIds.GetHashCode()}";
        }

        public static void RegisterCallback(string cacheKey, Action<string> callback)
        {
            lock (callbackMap)
            {
                if (!callbackMap.TryGetValue(cacheKey, out var callbacks))
                {
                    callbacks = new List<Action<string>>();
                    callbackMap[cacheKey] = callbacks;
                }
                callbacks.Add(callback);
            }
        }

        public static void ProcessPendingCallbacks(int maxPerTick = 5)
        {
            int processed = 0;
            lock (mainThreadActions)
            {
                while (mainThreadActions.Count > 0 && processed < maxPerTick)
                {
                    try
                    {
                        mainThreadActions.Dequeue()?.Invoke();
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"[AI Summarizer] Callback error: {ex.Message}");
                    }
                    processed++;
                }
            }
        }

        public static void Initialize()
        {
            if (isInitialized) return;
            try
            {
                var settings = RimTalk.MemoryPatch.RimTalkMemoryPatchMod.Settings;
                
                // Prefer using independent configuration
                if (!settings.useRimTalkAIConfig || !TryLoadFromRimTalk())
                {
                    apiKey = settings.independentApiKey;
                    apiUrl = settings.independentApiUrl;
                    model = settings.independentModel;
                    provider = settings.independentProvider;
                    
                    // If URL is empty, set default value based on provider
                    if (string.IsNullOrEmpty(apiUrl))
                    {
                        if (provider == "OpenAI")
                        {
                            apiUrl = "https://api.openai.com/v1/chat/completions";
                        }
                        else if (provider == "DeepSeek")
                        {
                            apiUrl = "https://api.deepseek.com/v1/chat/completions";
                        }
                        else if (provider == "Google")
                        {
                            apiUrl = "https://generativelanguage.googleapis.com/v1beta/models/MODEL_PLACEHOLDER:generateContent?key=API_KEY_PLACEHOLDER";
                        }
                    }
                    
                    // Validate configuration
                    if (string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(apiUrl))
                    {
                        Log.Warning("[AI] Configuration incomplete, using rule-based summary");
                        return;
                    }
                    
                    Log.Message($"[AI] Initialized ({provider}/{model})");
                    isInitialized = true;
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[AI] Init failed: {ex.Message}");
                isInitialized = false;
            }
        }

        /// <summary>
        /// Try to load configuration from RimTalk (compatibility mode)
        /// </summary>
        private static bool TryLoadFromRimTalk()
        {
            try
            {
                Assembly assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault((Assembly a) => a.GetName().Name == "RimTalk");
                if (assembly == null) return false;
                
                Type type = assembly.GetType("RimTalk.Settings");
                if (type == null) return false;
                
                MethodInfo method = type.GetMethod("Get", BindingFlags.Static | BindingFlags.Public);
                if (method == null) return false;
                
                object obj = method.Invoke(null, null);
                if (obj == null) return false;
                
                Type type2 = obj.GetType();
                MethodInfo method2 = type2.GetMethod("GetActiveConfig");
                if (method2 == null) return false;
                
                object obj2 = method2.Invoke(obj, null);
                if (obj2 == null) return false;
                
                Type type3 = obj2.GetType();
                
                FieldInfo field = type3.GetField("ApiKey");
                if (field != null)
                {
                    apiKey = (field.GetValue(obj2) as string);
                }
                
                FieldInfo field2 = type3.GetField("BaseUrl");
                if (field2 != null)
                {
                    apiUrl = (field2.GetValue(obj2) as string);
                }
                
                if (string.IsNullOrEmpty(apiUrl))
                {
                    FieldInfo field3 = type3.GetField("Provider");
                    if (field3 != null)
                    {
                        object value = field3.GetValue(obj2);
                        provider = value.ToString();
                        
                        if (provider == "OpenAI")
                        {
                            apiUrl = "https://api.openai.com/v1/chat/completions";
                        }
                        else if (provider == "DeepSeek")
                        {
                            apiUrl = "https://api.deepseek.com/v1/chat/completions";
                        }
                        else if (provider == "Google")
                        {
                            apiUrl = "https://generativelanguage.googleapis.com/v1beta/models/MODEL_PLACEHOLDER:generateContent?key=API_KEY_PLACEHOLDER";
                        }
                    }
                }
                
                FieldInfo field4 = type3.GetField("SelectedModel");
                if (field4 != null)
                {
                    model = (field4.GetValue(obj2) as string);
                }
                else
                {
                    FieldInfo field5 = type3.GetField("CustomModelName");
                    if (field5 != null)
                    {
                        model = (field5.GetValue(obj2) as string);
                    }
                }
                
                if (string.IsNullOrEmpty(model))
                {
                    model = "gpt-3.5-turbo";
                }
                
                if (!string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(apiUrl))
                {
                    Log.Message($"[AI] Loaded from RimTalk ({provider}/{model})");
                    isInitialized = true;
                    return true;
                }
                
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool IsAvailable()
        {
            if (!isInitialized) Initialize();
            return isInitialized;
        }

        public static string SummarizeMemories(Pawn pawn, List<MemoryEntry> memories, string promptTemplate)
        {
            if (!IsAvailable()) return null;

            string cacheKey = ComputeCacheKey(pawn, memories);

            lock (completedSummaries)
            {
                if (completedSummaries.TryGetValue(cacheKey, out string summary))
                {
                    return summary; // Return cached result directly if available
                }
            }

            lock (pendingSummaries)
            {
                if (pendingSummaries.Contains(cacheKey)) return null; // Already processing
                pendingSummaries.Add(cacheKey);
            }

            string prompt = BuildPrompt(pawn, memories, promptTemplate);

            Task.Run(async () =>
            {
                try
                {
                    string result = await CallAIAsync(prompt);
                    if (result != null)
                    {
                        lock (completedSummaries)
                        {
                            completedSummaries[cacheKey] = result;
                        }
                        lock (callbackMap)
                        {
                            if (callbackMap.TryGetValue(cacheKey, out var callbacks))
                            {
                                foreach (var cb in callbacks)
                                {
                                    lock (mainThreadActions)
                                    {
                                        mainThreadActions.Enqueue(() => cb(result));
                                    }
                                }
                                callbackMap.Remove(cacheKey);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error($"[AI Summarizer] Task failed: {ex.Message}");
                }
                finally
                {
                    lock (pendingSummaries)
                    {
                        pendingSummaries.Remove(cacheKey);
                    }
                }
            });

            return null; // Indicates that the process is async
        }

        private static string BuildPrompt(Pawn pawn, List<MemoryEntry> memories, string template)
        {
            var sb = new StringBuilder();
            
            // Generate different prompts based on template type
            if (template == "deep_archive")
            {
                // Deep archive: more concise, focus on core traits and milestone events
                sb.AppendLine($"Please deeply archive the memories of colonist {pawn.LabelShort}.");
                sb.AppendLine("\nThe following are summarized mid-term memories (ELS):");
                int i = 1;
                foreach (var m in memories.Take(15))
                {
                    sb.AppendLine($"{i}. {m.content}");
                    i++;
                }
                sb.AppendLine("\nArchiving requirements:");
                sb.AppendLine("1. Extract core character traits and personality features");
                sb.AppendLine("2. Summarize important milestone events and turning points");
                sb.AppendLine("3. Merge similar experiences, highlight long-term trends");
                sb.AppendLine("4. Express concisely, no more than 60 characters");
                sb.AppendLine("5. Output only the archive summary, no JSON or other formats");
                sb.AppendLine("\nExample: Skilled in construction and research, is the technical core of the colony. Successfully repelled a large-scale mechanoid attack in year 2. Built a deep friendship with the doctor.");
            }
            else // daily_summary or others
            {
                // Daily summary: regular summary, retain more details
                sb.AppendLine($"Please summarize the following memories for colonist {pawn.LabelShort}.");
                sb.AppendLine("\nMemory list:");
                int i = 1;
                foreach (var m in memories.Take(20))
                {
                    sb.AppendLine($"{i}. {m.content}");
                    i++;
                }
                sb.AppendLine("\nRequirements:");
                sb.AppendLine("1. Extract locations, people, events");
                sb.AppendLine("2. Merge similar events, mark frequency (×N)");
                sb.AppendLine("3. Express concisely, no more than 80 characters");
                sb.AppendLine("4. Output only the summary text, no JSON or other formats");
            }
            
            return sb.ToString();
        }

        private static string BuildJsonRequest(string prompt)
        {
            string str = prompt.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", "\\t");
			StringBuilder stringBuilder = new StringBuilder();
			bool flag = provider == "Google";
			if (flag)
			{
				stringBuilder.Append("{");
				stringBuilder.Append("\"contents\":[{");
				stringBuilder.Append("\"parts\":[{");
				stringBuilder.Append("\"text\":\"" + str + "\"");
				stringBuilder.Append("}]");
				stringBuilder.Append("}],");
				stringBuilder.Append("\"generationConfig\":{");
				stringBuilder.Append("\"temperature\":0.7,");
				stringBuilder.Append("\"maxOutputTokens\":200");
				bool flag2 = model.Contains("flash");
				if (flag2)
				{
					stringBuilder.Append(",\"thinkingConfig\":{\"thinkingBudget\":0}");
				}
				stringBuilder.Append("}");
				stringBuilder.Append("}");
			}
			else
			{
				stringBuilder.Append("{");
				stringBuilder.Append("\"model\":\"" + model + "\",");
				stringBuilder.Append("\"messages\":[");
				stringBuilder.Append("{\"role\":\"user\",");
				stringBuilder.Append("\"content\":\"" + str + "\"");
				stringBuilder.Append("}],");
				stringBuilder.Append("\"temperature\":0.7,");
				stringBuilder.Append("\"max_tokens\":200");
				stringBuilder.Append("}");
			}
			return stringBuilder.ToString();
        }

        private static async Task<string> CallAIAsync(string prompt)
        {
            const int MAX_RETRIES = 3;
            const int RETRY_DELAY_MS = 2000; // 2 seconds retry delay
            
            for (int attempt = 1; attempt <= MAX_RETRIES; attempt++)
            {
                try
                {
                    string actualUrl = apiUrl;
                    if (provider == "Google")
                    {
                        actualUrl = apiUrl.Replace("MODEL_PLACEHOLDER", model).Replace("API_KEY_PLACEHOLDER", apiKey);
                    }

                    if (attempt > 1)
                    {
                        Log.Message($"[AI Summarizer] Retry attempt {attempt}/{MAX_RETRIES}...");
                    }
                    else
                    {
                        Log.Message($"[AI Summarizer] Calling API: {actualUrl.Substring(0, Math.Min(60, actualUrl.Length))}...");
                    }

                    var request = (HttpWebRequest)WebRequest.Create(actualUrl);
                    request.Method = "POST";
                    request.ContentType = "application/json";
                    if (provider != "Google")
                    {
                        request.Headers["Authorization"] = $"Bearer {apiKey}";
                    }
                    request.Timeout = 30000;

                    string json = BuildJsonRequest(prompt);
                    byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
                    request.ContentLength = bodyRaw.Length;

                    using (var stream = await request.GetRequestStreamAsync())
                    {
                        await stream.WriteAsync(bodyRaw, 0, bodyRaw.Length);
                    }

                    using (var response = (HttpWebResponse)await request.GetResponseAsync())
                    using (var streamReader = new System.IO.StreamReader(response.GetResponseStream()))
                    {
                        string responseText = await streamReader.ReadToEndAsync();
                        string result = ParseResponse(responseText);
                        
                        if (attempt > 1)
                        {
                            Log.Message($"[AI Summarizer] ✅ Retry successful on attempt {attempt}");
                        }
                        
                        return result;
                    }
                }
                catch (WebException ex)
                {
                    bool shouldRetry = false;
                    string errorDetail = "";
                    
                    if (ex.Response != null)
                    {
                        using (var errorResponse = (HttpWebResponse)ex.Response)
                        using (var streamReader = new System.IO.StreamReader(errorResponse.GetResponseStream()))
                        {
                            string errorText = streamReader.ReadToEnd();
                            errorDetail = errorText.Substring(0, Math.Min(200, errorText.Length));
                            
                            // Determine whether to retry
                            if (errorResponse.StatusCode == HttpStatusCode.ServiceUnavailable || // 503
                                errorResponse.StatusCode == (HttpStatusCode)429 ||              // Too Many Requests
                                errorResponse.StatusCode == HttpStatusCode.GatewayTimeout ||    // 504
                                errorText.Contains("overloaded") ||
                                errorText.Contains("UNAVAILABLE"))
                            {
                                shouldRetry = true;
                            }
                            
                            Log.Warning($"[AI Summarizer] ⚠️ API Error (attempt {attempt}/{MAX_RETRIES}): {errorResponse.StatusCode} - {errorDetail}");
                        }
                    }
                    else
                    {
                        errorDetail = ex.Message;
                        Log.Warning($"[AI Summarizer] ⚠️ Network Error (attempt {attempt}/{MAX_RETRIES}): {errorDetail}");
                        shouldRetry = true; // Retry on network error as well
                    }
                    
                    // If it's the last attempt or should not retry, fail
                    if (attempt >= MAX_RETRIES || !shouldRetry)
                    {
                        Log.Error($"[AI Summarizer] ❌ Failed after {attempt} attempts. Last error: {errorDetail}");
                        return null;
                    }
                    
                    // Wait and retry
                    await Task.Delay(RETRY_DELAY_MS * attempt); // Incremental delay: 2s, 4s, 6s
                }
                catch (Exception ex)
                {
                    Log.Error($"[AI Summarizer] ❌ Unexpected error: {ex.GetType().Name} - {ex.Message}");
                    return null;
                }
            }
            
            return null;
        }

        private static string ParseResponse(string responseText)
        {
            try
            {
                var match = System.Text.RegularExpressions.Regex.Match(responseText, provider == "Google" ? @"""text""\s*:\s*""(.*?)""" : @"""content""\s*:\s*""(.*?)""");
                if (match.Success) return System.Text.RegularExpressions.Regex.Unescape(match.Groups[1].Value);
            }
            catch (Exception ex)
            {
                Log.Error($"[AI Summarizer] ❌ Parse error: {ex.Message}");
            }
            return null;
        }
    }
}
