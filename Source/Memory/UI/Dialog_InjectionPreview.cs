using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using RimWorld;
using RimTalk.MemoryPatch;

namespace RimTalk.Memory.Debug
{
    /// <summary>
    /// Debug Previewer - Simulate expected RimTalk JSON, analyze memory and knowledge injection content
    /// </summary>
    public class Dialog_InjectionPreview : Window
    {
        private Pawn selectedPawn;
        private Pawn targetPawn;  // ⭐ 新增：目标Pawn
        private Vector2 scrollPosition;
        private string cachedPreview = "";
        private int cachedMemoryCount = 0;
        private int cachedKnowledgeCount = 0;

        public override Vector2 InitialSize => new Vector2(1000f, 750f);

        public Dialog_InjectionPreview()
        {
            this.doCloseX = true;
            this.doCloseButton = true;
            this.closeOnClickedOutside = false;
            this.absorbInputAroundWindow = true;
            
            // 默认选择第一个殖民者
            if (Find.CurrentMap != null)
            {
                selectedPawn = Find.CurrentMap.mapPawns.FreeColonists.FirstOrDefault();
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            float yPos = 0f;

            // Title
            Text.Font = GameFont.Medium;
            GUI.color = new Color(1f, 0.9f, 0.7f);
            Widgets.Label(new Rect(0f, yPos, 500f, 35f), "🔍 Debug Previewer - RimTalk JSON Simulation");
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            yPos += 40f;

            // Colonist selector (current + target)
            DrawPawnSelectors(new Rect(0f, yPos, inRect.width, 80f));  // ⬅️ Increased height
            yPos += 85f;

            if (selectedPawn == null)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.gray;
                Widgets.Label(new Rect(0f, inRect.height / 2 - 20f, inRect.width, 40f), 
                    "No available colonist\n\nPlease enter the game and load a save");
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                return;
            }

            // Statistics
            DrawStats(new Rect(0f, yPos, inRect.width, 80f));
            yPos += 85f;

            // Refresh button
            Rect refreshButtonRect = new Rect(inRect.width - 110f, yPos, 100f, 35f);
            if (Widgets.ButtonText(refreshButtonRect, "Refresh Preview"))
            {
                RefreshPreview();
            }
            yPos += 40f;

            // Preview area
            Rect previewRect = new Rect(0f, yPos, inRect.width, inRect.height - yPos - 50f);
            DrawPreview(previewRect);
        }

        private void DrawPawnSelectors(Rect rect)
        {
            // First row: current pawn selector
            GUI.color = new Color(0.8f, 0.9f, 1f);
            Widgets.Label(new Rect(rect.x, rect.y, 120f, rect.height / 2), "Current Pawn:");
            GUI.color = Color.white;

            Rect buttonRect = new Rect(rect.x + 130f, rect.y, 200f, 35f);
            
            string label = selectedPawn != null ? selectedPawn.LabelShort : "None";
            if (Widgets.ButtonText(buttonRect, label))
            {
                ShowPawnSelectionMenu(isPrimary: true);
            }

            // Show selected pawn basic info
            if (selectedPawn != null)
            {
                GUI.color = Color.gray;
                string info = $"{selectedPawn.def.label}";
                if (selectedPawn.gender != null)
                    info += $" | {selectedPawn.gender.GetLabel()}";
                Widgets.Label(new Rect(rect.x + 340f, rect.y + 8f, 300f, rect.height / 2), info);
                GUI.color = Color.white;
            }

            // Second row: target pawn selector ⭐ 新增
            float secondRowY = rect.y + 40f;
            GUI.color = new Color(1f, 0.9f, 0.8f);
            Widgets.Label(new Rect(rect.x, secondRowY, 120f, rect.height / 2), "Target Pawn:");
            GUI.color = Color.white;

            Rect targetButtonRect = new Rect(rect.x + 130f, secondRowY, 200f, 35f);
            
            string targetLabel = targetPawn != null ? targetPawn.LabelShort : "None (Click to select)";
            if (Widgets.ButtonText(targetButtonRect, targetLabel))
            {
                ShowPawnSelectionMenu(isPrimary: false);
            }

            // Show target pawn info
            if (targetPawn != null)
            {
                GUI.color = Color.gray;
                string targetInfo = $"{targetPawn.def.label}";
                if (targetPawn.gender != null)
                    targetInfo += $" | {targetPawn.gender.GetLabel()}";
                Widgets.Label(new Rect(rect.x + 340f, secondRowY + 8f, 300f, rect.height / 2), targetInfo);
                GUI.color = Color.white;
                
                // Clear button
                Rect clearButtonRect = new Rect(rect.x + 650f, secondRowY, 80f, 35f);
                if (Widgets.ButtonText(clearButtonRect, "Clear"))
                {
                    targetPawn = null;
                    cachedPreview = ""; // Clear cache
                }
            }
        }

        /// <summary>
        /// Show Pawn selection menu (supports primary and target pawn)
        /// </summary>
        private void ShowPawnSelectionMenu(bool isPrimary)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            
            if (Find.CurrentMap != null)
            {
                foreach (var pawn in Find.CurrentMap.mapPawns.FreeColonists)
                {
                    Pawn localPawn = pawn;
                    
                    // 构建选项标签
                    string optionLabel = pawn.LabelShort;
                    
                    // 如果是选择目标角色，且与当前角色相同，添加提示
                    if (!isPrimary && selectedPawn != null && pawn == selectedPawn)
                    {
                        optionLabel += " (Same as current)";
                    }
                    
                    options.Add(new FloatMenuOption(optionLabel, delegate
                    {
                        if (isPrimary)
                        {
                            selectedPawn = localPawn;
                            // 如果新选的当前角色与目标角色相同，清除目标角色
                            if (targetPawn == localPawn)
                            {
                                targetPawn = null;
                            }
                        }
                        else
                        {
                            targetPawn = localPawn;
                        }
                        cachedPreview = ""; // 清空缓存，强制刷新
                    }));
                }
            }

            if (options.Count > 0)
            {
                Find.WindowStack.Add(new FloatMenu(options));
            }
        }

        private void DrawStats(Rect rect)
        {
            if (selectedPawn == null) return;

            var memoryComp = selectedPawn.TryGetComp<FourLayerMemoryComp>();
            if (memoryComp == null)
            {
                GUI.color = Color.yellow;
                Widgets.Label(rect, "This colonist does not have a memory component");
                GUI.color = Color.white;
                return;
            }

            // 背景框
            Widgets.DrawBoxSolid(rect, new Color(0.2f, 0.2f, 0.2f, 0.3f));
            Rect innerRect = rect.ContractedBy(5f);

            float x = innerRect.x;
            float lineHeight = Text.LineHeight;

            // 第一行 - 记忆统计
            GUI.color = new Color(0.8f, 1f, 0.8f);
            Widgets.Label(new Rect(x, innerRect.y, 150f, lineHeight), "Memory Layer Stats:");
            GUI.color = Color.white;

            x += 120f;
            GUI.color = new Color(0.7f, 0.7f, 1f);
            Widgets.Label(new Rect(x, innerRect.y, 200f, lineHeight), 
                $"ABM: {memoryComp.ActiveMemories.Count}/6 (Pinned, not injected)");
            GUI.color = Color.white;
            
            x += 220f;
            Widgets.Label(new Rect(x, innerRect.y, 150f, lineHeight), 
                $"SCM: {memoryComp.SituationalMemories.Count}");
            
            x += 120f;
            Widgets.Label(new Rect(x, innerRect.y, 150f, lineHeight), 
                $"ELS: {memoryComp.EventLogMemories.Count}");
            
            x += 120f;
            Widgets.Label(new Rect(x, innerRect.y, 150f, lineHeight), 
                $"CLPA: {memoryComp.ArchiveMemories.Count}");

            // 第二行 - 常识统计
            x = innerRect.x;
            GUI.color = new Color(1f, 1f, 0.8f);
            Widgets.Label(new Rect(x, innerRect.y + lineHeight + 5f, 150f, lineHeight), "Knowledge Base Stats:");
            GUI.color = Color.white;

            x += 120f;
            var library = MemoryManager.GetCommonKnowledge();
            int totalKnowledge = library.Entries.Count;
            int enabledKnowledge = library.Entries.Count(e => e.isEnabled);
            
            Widgets.Label(new Rect(x, innerRect.y + lineHeight + 5f, 300f, lineHeight), 
                $"Total: {totalKnowledge} | Enabled: {enabledKnowledge}");

            // 第三行 - 注入配置
            x = innerRect.x;
            GUI.color = new Color(0.8f, 0.8f, 1f);
            Widgets.Label(new Rect(x, innerRect.y + lineHeight * 2 + 10f, 150f, lineHeight), "Injection Config:");
            GUI.color = Color.white;

            x += 120f;
            var settings = RimTalkMemoryPatchMod.Settings;
            if (settings != null)
            {
                string mode = settings.useDynamicInjection ? "Dynamic Scoring" : "Static Order";
                Widgets.Label(new Rect(x, innerRect.y + lineHeight * 2 + 10f, 700f, lineHeight), 
                    $"Mode: {mode} | Max Memories: {settings.maxInjectedMemories} | Max Knowledge: {settings.maxInjectedKnowledge} | " +
                    $"Memory Threshold: {settings.memoryScoreThreshold:F2} | Knowledge Threshold: {settings.knowledgeScoreThreshold:F2}");
            }
        }

        private void DrawPreview(Rect rect)
        {
            // 如果缓存为空，自动刷新
            if (string.IsNullOrEmpty(cachedPreview))
            {
                RefreshPreview();
            }

            // 背景
            Widgets.DrawBoxSolid(rect, new Color(0.1f, 0.1f, 0.1f, 0.8f));

            // 滚动视图
            Rect innerRect = rect.ContractedBy(10f);
            float contentHeight = Text.CalcHeight(cachedPreview, innerRect.width - 20f);
            Rect viewRect = new Rect(0f, 0f, innerRect.width - 20f, contentHeight + 50f);

            Widgets.BeginScrollView(innerRect, ref scrollPosition, viewRect);

            // 显示内容
            Text.Font = GameFont.Small;
            GUI.color = new Color(0.9f, 0.9f, 0.9f);
            Widgets.Label(new Rect(0f, 0f, viewRect.width, contentHeight), cachedPreview);
            GUI.color = Color.white;

            Widgets.EndScrollView();
        }

        private void RefreshPreview()
        {
            if (selectedPawn == null)
            {
                cachedPreview = "No colonist selected";
                return;
            }

            var memoryComp = selectedPawn.TryGetComp<FourLayerMemoryComp>();
            if (memoryComp == null)
            {
                cachedPreview = "This colonist does not have a memory component";
                return;
            }

            var settings = RimTalkMemoryPatchMod.Settings;
            if (settings == null)
            {
                cachedPreview = "Unable to load Mod settings";
                return;
            }

            try
            {
                var preview = new System.Text.StringBuilder();
                
                // ===== 模拟 RimTalk JSON 结构 =====
                preview.AppendLine("╔════════════════════════════════════════════════════════════════════════╗");
                preview.AppendLine("║        RimTalk API JSON 请求模拟 (ExpandMemory 注入部分)             ║");
                preview.AppendLine("╚════════════════════════════════════════════════════════════════════════╝");
                preview.AppendLine();
                
                preview.AppendLine($"殖民者: {selectedPawn.LabelShort}");
                preview.AppendLine($"时间: {Find.TickManager.TicksGame.ToStringTicksToPeriod()}");
                preview.AppendLine($"注入模式: {(settings.useDynamicInjection ? "动态评分" : "静态顺序")}");
                preview.AppendLine();
                
                // 先获取记忆和常识内容
                string memoryInjection = null;
                string knowledgeInjection = null;
                List<DynamicMemoryInjection.MemoryScore> memoryScores = null;
                List<KnowledgeScore> knowledgeScores = null;

                if (settings.useDynamicInjection)
                {
                    memoryInjection = DynamicMemoryInjection.InjectMemoriesWithDetails(
                        memoryComp, 
                        "", 
                        settings.maxInjectedMemories,
                        out memoryScores
                    );
                }

                var library = MemoryManager.GetCommonKnowledge();
                KeywordExtractionInfo keywordInfo;
                
                // 构造测试上下文：使用角色名作为种子，这样可以触发关键词匹配
                string testContext = selectedPawn != null ? selectedPawn.LabelShort : "";
                if (targetPawn != null)
                {
                    testContext += " " + targetPawn.LabelShort;
                }
                
                // 传递targetPawn参数 ⭐
                knowledgeInjection = library.InjectKnowledgeWithDetails(
                    testContext,  // 传递角色名作为上下文，触发关键词匹配
                    settings.maxInjectedKnowledge,
                    out knowledgeScores,
                    out keywordInfo,
                    selectedPawn,  // 传递当前Pawn以提取角色关键词
                    targetPawn     // 传递目标Pawn ⭐
                );

                cachedMemoryCount = memoryScores?.Count ?? 0;
                cachedKnowledgeCount = knowledgeScores?.Count ?? 0;
                
                // 构建完整的system content
                var systemContent = new System.Text.StringBuilder();
                
                // 【优先级1: 常识库】- 放在最上方，可以覆盖RimTalk内置提示词
                if (!string.IsNullOrEmpty(knowledgeInjection))
                {
                    systemContent.AppendLine("【常识】");
                    systemContent.AppendLine(knowledgeInjection);
                    systemContent.AppendLine();
                }
                
                // 【优先级2: RimTalk内置提示词将在这里】
                systemContent.AppendLine("你是一个RimWorld殖民地的角色扮演AI。");
                systemContent.AppendLine($"你正在扮演 {selectedPawn.LabelShort}。");
                systemContent.AppendLine();
                
                // 【优先级3: 记忆】- 放在最后，提供上下文
                if (!string.IsNullOrEmpty(memoryInjection))
                {
                    systemContent.AppendLine("【记忆】");
                    systemContent.AppendLine(memoryInjection);
                    systemContent.AppendLine();
                }

                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine("📋 完整的 JSON 请求结构:");
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine();
                
                preview.AppendLine("{");
                preview.AppendLine("  \"model\": \"gpt-4\",");
                preview.AppendLine("  \"messages\": [");
                preview.AppendLine("    {");
                preview.AppendLine("      \"role\": \"system\",");
                preview.AppendLine("      \"content\": \"");
                
                // 显示实际的system content，带缩进和转义
                var systemLines = systemContent.ToString().Split('\n');
                foreach (var line in systemLines.Take(20)) // 限制显示前20行
                {
                    if (!string.IsNullOrEmpty(line))
                    {
                        string escapedLine = line.Replace("\"", "\\\"").Replace("\r", "");
                        preview.AppendLine($"        {escapedLine}");
                    }
                }
                
                if (systemLines.Length > 20)
                {
                    preview.AppendLine($"        ... (共 {systemLines.Length} 行，省略剩余部分)");
                }
                
                preview.AppendLine("      \"");
                preview.AppendLine("    }, ");
                preview.AppendLine("    {");
                preview.AppendLine("      \"role\": \"user\", ");
                preview.AppendLine("      \"content\": \"[用户输入的对话内容]\"");
                preview.AppendLine("    }");
                preview.AppendLine("  ],");
                preview.AppendLine("  \"temperature\": 0.7,");
                preview.AppendLine("  \"max_tokens\": 500");
                preview.AppendLine("}");
                preview.AppendLine();
                
                // ===== 记忆注入详细分析 =====
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine("📝 【ExpandMemory - 记忆注入详细分析】");
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine();

                if (memoryInjection != null && memoryScores != null)
                {
                    preview.AppendLine($"🎯 动态评分选择了 {memoryScores.Count} 条记忆");
                    preview.AppendLine($"📊 评分阈值: {settings.memoryScoreThreshold:F2} (低于此分数不注入)");
                    preview.AppendLine();

                    // 显示评分详情
                    for (int i = 0; i < memoryScores.Count; i++)
                    {
                        var score = memoryScores[i];
                        var memory = score.Memory;
                        
                        // 使用颜色代码标注来源
                        string source = GetMemorySourceTag(memory.layer);
                        string colorTag = GetMemoryColorTag(memory.layer);
                        
                        preview.AppendLine($"[{i + 1}] {colorTag} 评分: {score.TotalScore:F3}");
                        preview.AppendLine($"    来源: {source} | 类型: {memory.TypeName}");
                        preview.AppendLine($"    ├─ 重要性: {score.ImportanceScore:F3}");
                        preview.AppendLine($"    ├─ 关键词: {score.KeywordScore:F3}");
                        preview.AppendLine($"    ├─ 时间: {score.TimeScore:F3} (SCM/ELS不计时间)");
                        preview.AppendLine($"    └─ 加成: {score.BonusScore:F3} (层级+固定+编辑)");
                        preview.AppendLine($"    内容: \"{memory.content}\"");
                        preview.AppendLine();
                    }
                }
                else
                {
                    preview.AppendLine("⚠️ 没有记忆达到阈值，返回 null (不注入记忆)");
                    preview.AppendLine($"📊 当前阈值: {settings.memoryScoreThreshold:F2}");
                    preview.AppendLine();
                }

                preview.AppendLine();
                
                // ===== 常识注入详细分析 =====
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine("🎓 【ExpandMemory - 常识库注入详细分析】");
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine();

                if (knowledgeInjection != null && knowledgeScores != null)
                {
                    preview.AppendLine($"🎯 动态评分选择了 {knowledgeScores.Count} 条常识");
                    preview.AppendLine($"📊 评分阈值: {settings.knowledgeScoreThreshold:F2} (低于此分数不注入)");
                    preview.AppendLine();

                    for (int i = 0; i < knowledgeScores.Count; i++)
                    {
                        var score = knowledgeScores[i];
                        preview.AppendLine($"[{i + 1}] 📘 评分: {score.Score:F3}");
                        preview.AppendLine($"    标签: [{score.Entry.tag}]");
                        preview.AppendLine($"    重要性: {score.Entry.importance:F2}");
                        preview.AppendLine($"    内容: \"{score.Entry.content}\"");
                        preview.AppendLine();
                    }
                }
                else
                {
                    preview.AppendLine("⚠️ 没有常识达到阈值，返回 null (不注入常识)");
                    preview.AppendLine($"📊 当前阈值: {settings.knowledgeScoreThreshold:F2}");
                    preview.AppendLine();
                }

                // ===== 关键词提取详情 =====
                if (keywordInfo != null)
                {
                    preview.AppendLine();
                    preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                    preview.AppendLine("🔑 【关键词提取详情】");
                    preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                    preview.AppendLine();
                    
                    // 当前角色信息
                    preview.AppendLine($"【当前角色】: {selectedPawn.LabelShort}");
                    
                    // 目标角色信息 ⭐ 新增
                    if (targetPawn != null)
                    {
                        preview.AppendLine($"【目标角色】: {targetPawn.LabelShort}");
                    }
                    
                    preview.AppendLine($"从上下文提取: {keywordInfo.ContextKeywords.Count} 个关键词");
                    preview.AppendLine($"从角色信息提取: {keywordInfo.PawnKeywordsCount} 个关键词");
                    preview.AppendLine($"总关键词: {keywordInfo.TotalKeywords} 个");
                    preview.AppendLine();
                    
                    // 显示PawnInfo（仅显示当前角色的详细信息）
                    if (keywordInfo.PawnInfo != null)
                    {
                        var pawnInfo = keywordInfo.PawnInfo;
                        preview.AppendLine($"【{pawnInfo.PawnName} 的关键词分类】");
                        preview.AppendLine();
                        
                        if (pawnInfo.NameKeywords.Count > 0)
                        {
                            preview.AppendLine($"👤 名字关键词 ({pawnInfo.NameKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.NameKeywords));
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.AgeKeywords.Count > 0)
                        {
                            preview.AppendLine($"🎂 年龄关键词 ({pawnInfo.AgeKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.AgeKeywords));
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.GenderKeywords.Count > 0)
                        {
                            preview.AppendLine($"⚥ 性别关键词 ({pawnInfo.GenderKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.GenderKeywords));
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.RaceKeywords.Count > 0)
                        {
                            preview.AppendLine($"🧬 种族关键词 ({pawnInfo.RaceKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.RaceKeywords));
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.TraitKeywords.Count > 0)
                        {
                            preview.AppendLine($"🎭 特质关键词 ({pawnInfo.TraitKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.TraitKeywords.Take(10)));
                            if (pawnInfo.TraitKeywords.Count > 10)
                                preview.AppendLine($"... 还有 {pawnInfo.TraitKeywords.Count - 10} 个");
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.SkillKeywords.Count > 0)
                        {
                            preview.AppendLine($"🛠️ 技能关键词 ({pawnInfo.SkillKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.SkillKeywords));
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.SkillLevelKeywords.Count > 0)
                        {
                            preview.AppendLine($"⭐ 技能等级关键词 ({pawnInfo.SkillLevelKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.SkillLevelKeywords.Distinct()));
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.HealthKeywords.Count > 0)
                        {
                            preview.AppendLine($"💚 健康状况关键词 ({pawnInfo.HealthKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.HealthKeywords.Distinct()));
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.RelationshipKeywords.Count > 0)
                        {
                            preview.AppendLine($"👥 关系网络关键词 ({pawnInfo.RelationshipKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.RelationshipKeywords.Take(10)));
                            if (pawnInfo.RelationshipKeywords.Count > 10)
                                preview.AppendLine($"... 还有 {pawnInfo.RelationshipKeywords.Count - 10} 个");
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.BackstoryKeywords.Count > 0)
                        {
                            preview.AppendLine($"📖 背景故事关键词 ({pawnInfo.BackstoryKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.BackstoryKeywords.Take(15)));
                            if (pawnInfo.BackstoryKeywords.Count > 15)
                                preview.AppendLine($"... 还有 {pawnInfo.BackstoryKeywords.Count - 15} 个");
                            preview.AppendLine();
                        }
                        
                        if (pawnInfo.ChildhoodKeywords.Count > 0)
                        {
                            preview.AppendLine($"🎈 童年背景关键词 ({pawnInfo.ChildhoodKeywords.Count}个)");
                            preview.AppendLine(string.Join(", ", pawnInfo.ChildhoodKeywords.Take(15)));
                            if (pawnInfo.ChildhoodKeywords.Count > 15)
                                preview.AppendLine($"... 还有 {pawnInfo.ChildhoodKeywords.Count - 15} 个");
                            preview.AppendLine();
                        }
                    }
                    
                    // 如果有目标角色，显示提示信息 ⭐
                    if (targetPawn != null)
                    {
                        preview.AppendLine($"💡 【提示】");
                        preview.AppendLine($"目标角色 {targetPawn.LabelShort} 的关键词已合并到总关键词池中");
                        preview.AppendLine($"用于常识匹配，但详细分类仅显示当前角色");
                        preview.AppendLine();
                    }
                }

                preview.AppendLine();
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine("📊 【注入统计】");
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine();
                preview.AppendLine($"✅ 记忆注入: {cachedMemoryCount} 条");
                preview.AppendLine($"✅ 常识注入: {cachedKnowledgeCount} 条");
                preview.AppendLine($"📦 总Token估算: ~{EstimateTokens(memoryInjection, knowledgeInjection)} tokens");
                preview.AppendLine($"💰 API成本估算: ~${EstimateCost(memoryInjection, knowledgeInjection):F4} (GPT-4)");
                preview.AppendLine();
                
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine("感谢使用 RimTalk 调试预览器！");
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine();
                
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine("💡 【颜色标注说明】");
                preview.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━══");
                preview.AppendLine();
                preview.AppendLine("🟦 [ABM] - 超短期记忆 (不会被注入，保留给 TalkHistory)");
                preview.AppendLine("🟨 [SCM] - 短期记忆 (近期事件，无时间加成)");
                preview.AppendLine("🟧 [ELS] - 中期记忆 (AI总结，无时间加成)");
                preview.AppendLine("🟪 [CLPA] - 长期记忆 (核心人设，有时间加成)");
                preview.AppendLine("📘 [常识] - 常识库条目 (世界观/背景知识)");
                preview.AppendLine();

                cachedPreview = preview.ToString();
            }
            catch (Exception ex)
            {
                cachedPreview = $"生成预览时发生错误: {ex.Message}";
            }
        }

        private string GetMemorySourceTag(MemoryLayer layer)
        {
            switch (layer)
            {
                case MemoryLayer.Active:
                    return "ABM (不注入)";
                case MemoryLayer.Situational:
                    return "SCM (ExpandMemory)";
                case MemoryLayer.EventLog:
                    return "ELS (ExpandMemory)";
                case MemoryLayer.Archive:
                    return "CLPA (ExpandMemory)";
                default:
                    return "Unknown";
            }
        }
        
        private string GetMemoryColorTag(MemoryLayer layer)
        {
            switch (layer)
            {
                case MemoryLayer.Active:
                    return "🟦";
                case MemoryLayer.Situational:
                    return "🟨";
                case MemoryLayer.EventLog:
                    return "🟧";
                case MemoryLayer.Archive:
                    return "🟪";
                default:
                    return "⬜";
            }
        }
        
        private int EstimateTokens(string memoryText, string knowledgeText)
        {
            int total = 0;
            
            if (!string.IsNullOrEmpty(memoryText))
            {
                // 中文约 1.5 字符 = 1 token
                total += (int)(memoryText.Length / 1.5f);
            }
            
            if (!string.IsNullOrEmpty(knowledgeText))
            {
                total += (int)(knowledgeText.Length / 1.5f);
            }
            
            return total;
        }
        
        private float EstimateCost(string memoryText, string knowledgeText)
        {
            int tokens = EstimateTokens(memoryText, knowledgeText);
            // GPT-4 input cost: $0.03 per 1K tokens
            return tokens * 0.03f / 1000f;
        }
    }
}
