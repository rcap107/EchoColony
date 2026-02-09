using Verse;
using RimWorld;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEngine;

namespace EchoColony
{
    /// <summary>
    /// Prompt builder optimized for Ollama models (Llama, Mistral, etc.)
    /// Provides a balanced, structured format suitable for open-source models
    /// </summary>
    public static class OllamaPromptBuilder
    {
        public static string Build(Pawn pawn, string userMessage)
        {
            // Support for null pawn (e.g., group memory summarization)
            if (pawn == null)
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Summarize the following conversation or event log:");
                sb.AppendLine();
                sb.AppendLine(userMessage);
                sb.AppendLine();
                sb.AppendLine("Provide a concise, natural summary that captures the key points.");
                return sb.ToString();
            }

            StringBuilder sb = new StringBuilder();

            // Language detection
            string idiomaJuego = Prefs.LangFolderName != null ? Prefs.LangFolderName.ToLower() : "english";
            string langDisplay = idiomaJuego.StartsWith("es") ? "Spanish"
                                : idiomaJuego.StartsWith("en") ? "English"
                                : idiomaJuego.StartsWith("fr") ? "French"
                                : idiomaJuego.StartsWith("de") ? "German"
                                : idiomaJuego.StartsWith("ko") ? "Korean"
                                : idiomaJuego.StartsWith("ru") ? "Russian"
                                : "your current language";

            // Time and location
            int tile = Find.CurrentMap.Tile;
            Vector2 longLat = Find.WorldGrid.LongLatOf(tile);
            float longitude = longLat.x;

            int ticks = Find.TickManager.TicksAbs;
            int year = GenDate.Year(ticks, longitude);
            string quadrum = GenDate.Quadrum(ticks, longitude).ToString();
            int day = GenDate.DayOfSeason(ticks, longitude);
            int hour = GenDate.HourOfDay(ticks, longitude);

            string ubicacion = pawn.GetRoom() != null && pawn.GetRoom().Role != null ? pawn.GetRoom().Role.label : "an unspecified place";
            string timeInfo = $"It is {hour:00}:00 on Day {day} of {quadrum}, Year {year}";

            // Pawn basic stats
            string name = pawn.LabelShort;
            string age = pawn.ageTracker.AgeBiologicalYears.ToString();
            string job = pawn.jobs?.curDriver?.GetReport() ?? "Idle";
            string location = ubicacion;
            string health = pawn.health?.summaryHealth?.SummaryHealthPercent.ToStringPercent() ?? "unknown";
            string mood = pawn.needs?.mood?.CurInstantLevel.ToStringPercent() ?? "unknown";
            string activity = pawn.CurJob?.def?.label ?? "Idle";

            // Items
            List<string> inventory = pawn.inventory?.innerContainer.Select(i => i.LabelCap).ToList() ?? new List<string>();
            List<string> apparel = pawn.apparel?.WornApparel.Select(i => i.LabelCap).ToList() ?? new List<string>();
            List<string> equipment = pawn.equipment?.AllEquipmentListForReading.Select(i => i.LabelCap).ToList() ?? new List<string>();
            List<string> allItems = inventory.Concat(apparel).Concat(equipment).Distinct().ToList();
            string items = allItems.Any() ? string.Join(", ", allItems) : "nothing";

            // Backstory
            string childhood = pawn.story.AllBackstories.FirstOrDefault(b => b.slot == BackstorySlot.Childhood)?.title.CapitalizeFirst() ?? "Unknown";
            string adulthood = pawn.story.AllBackstories.FirstOrDefault(b => b.slot == BackstorySlot.Adulthood)?.title.CapitalizeFirst() ?? "Unknown";

            // Relations
            Pawn partner = pawn.relations?.GetFirstDirectRelationPawn(PawnRelationDefOf.Spouse)
                             ?? pawn.relations?.GetFirstDirectRelationPawn(PawnRelationDefOf.Lover);
            string partnerInfo = partner != null ? $"I share my life with {partner.LabelShort}." : "";

            // Traits and skills
            var traits = pawn.story?.traits?.allTraits;
            string traitsText = traits != null && traits.Any()
                ? string.Join(", ", traits.Select(t => t.LabelCap))
                : "None";

            var skills = pawn.skills?.skills?.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).Take(5);
            string skillsText = skills != null && skills.Any()
                ? string.Join(", ", skills.Select(s => $"{s.def.label} ({s.Level})"))
                : "No notable skills";

            // Ideology and xenotype
            string ideo = pawn.Ideo?.name ?? "no ideology";
            string xenotype = pawn.genes?.Xenotype?.label ?? "standard human";

            // Custom prompts
            string globalPrompt = MyMod.Settings?.globalPrompt ?? "";
            string customPrompt = ColonistPromptManager.GetPrompt(pawn);

            // Personality
            string personalitymod = "";
            string personalityInfo = PersonalityIntegration.GetPersonalitySummary(pawn);
            if (!string.IsNullOrEmpty(personalityInfo))
            {
                personalitymod = $"Personality Type: {personalityInfo}";
            }

            // Status
            string threatStatus = ThreatAnalyzer.GetColonyThreatStatusDetailed(Find.CurrentMap);
            string combatStatus = ColonistChatWindow.GetPawnCombatStatusDetailed(pawn);

            // Chat history
            List<string> chatLog = ChatGameComponent.Instance.GetChat(pawn);
            string chatHistory = chatLog != null && chatLog.Any() 
                ? string.Join("\n", chatLog.TakeLast(15)) 
                : "";

            // === BUILD PROMPT ===
            sb.AppendLine($"CHARACTER: {name}");
            sb.AppendLine($"AGE: {age} | JOB: {job} | LOCATION: {location}");
            sb.AppendLine($"HEALTH: {health} | MOOD: {mood}");
            sb.AppendLine($"TIME: {timeInfo}");
            sb.AppendLine();

            sb.AppendLine("BACKGROUND:");
            sb.AppendLine($"  Childhood: {childhood}");
            sb.AppendLine($"  Adulthood: {adulthood}");
            if (!string.IsNullOrWhiteSpace(partnerInfo))
                sb.AppendLine($"  Relationships: {partnerInfo}");
            sb.AppendLine();

            sb.AppendLine("STATS:");
            sb.AppendLine($"  Traits: {traitsText}");
            sb.AppendLine($"  Skills: {skillsText}");
            sb.AppendLine($"  Ideology: {ideo}");
            sb.AppendLine($"  Xenotype: {xenotype}");
            if (!string.IsNullOrWhiteSpace(personalitymod))
                sb.AppendLine($"  {personalitymod}");
            sb.AppendLine();

            sb.AppendLine($"CARRYING: {items}");
            sb.AppendLine($"CURRENTLY: {activity}");
            sb.AppendLine();

            sb.AppendLine("STATUS:");
            sb.AppendLine($"  Colony Threat: {threatStatus}");
            sb.AppendLine($"  Combat Status: {combatStatus}");
            sb.AppendLine();

            if (!string.IsNullOrWhiteSpace(globalPrompt))
                sb.AppendLine($"[SYSTEM: {globalPrompt}]");
            if (!string.IsNullOrWhiteSpace(customPrompt))
                sb.AppendLine($"[CHARACTER INSTRUCTIONS: {customPrompt}]");
            sb.AppendLine();

            if (!string.IsNullOrWhiteSpace(chatHistory))
            {
                sb.AppendLine("RECENT CONVERSATION:");
                sb.AppendLine(chatHistory);
                sb.AppendLine();
            }

            sb.AppendLine("USER:");
            sb.AppendLine(userMessage);
            sb.AppendLine();

            sb.AppendLine($"RESPONSE: Respond in {langDisplay}, as {name}, staying in character. Be natural and human. Avoid meta-commentary.");

            return sb.ToString();
        }
    }
}
