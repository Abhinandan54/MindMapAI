using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using MindMapAI.Models;
using Microsoft.Extensions.Configuration;

namespace MindMapAI.Services;

/// <summary>
/// MindMapAI – calls Google Gemini's native generateContent REST API directly.
/// Endpoint: POST https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={apiKey}
/// Streaming endpoint: …:streamGenerateContent?alt=sse&key={apiKey}
/// </summary>
public class MindMapAIService
{
    private readonly HttpClient _http;
    private readonly string? _apiKey;
    private readonly string _model;

    // The mental-health system context prepended to every conversation
    private const string SystemContext =
        "You are MindMapAI, a compassionate and knowledgeable mental wellness companion built into a " +
        "mental health self-assessment website. Your role is to have warm, natural, evidence-informed " +
        "conversations about mental health. Be conversational, thoughtful, and human — NOT robotic or generic. " +
        "When the user asks for an assessment summary, explanation, breakdown, or coping plan, give a rich, " +
        "well-structured, detailed response using clear headings or bullet points: explain what their scores mean " +
        "in everyday language, highlight both areas needing care and areas of resilience, and provide specific, " +
        "practical next steps. Keep brief greetings concise, and match depth to what the user asks. " +
        "You never diagnose. You encourage professional help for serious concerns. " +
        "If the user mentions self-harm or suicide, provide iCall India (9152987821), Tele-MANAS (14416), and AASRA (9820466627) " +
        "and urge them to call immediately.";

    public MindMapAIService(IHttpClientFactory httpFactory, IConfiguration config)
    {
        _http   = httpFactory.CreateClient("MindMapAI");
        _apiKey = config["AI:ApiKey"];
        _model  = config["AI:Model"] ?? "gemini-flash-lite-latest";
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// After Phase 1 baseline screening, analyzes user's responses and generates
    /// unique, personalized follow-up questions that probe deeper into areas
    /// where the user showed elevated scores.
    /// </summary>
    public async Task<List<QuestionCategory>?> GenerateFollowUpQuestionsAsync(
        Dictionary<int, int> phase1Answers,
        List<QuestionCategory> phase1Categories,
        AssessmentResult phase1Result,
        string lang = "en")
    {
        if (!HasApiKey()) return null;

        try
        {
            // Build a detailed summary of Phase 1 results for the AI
            var categoryBreakdown = phase1Result.Categories.Select(c =>
                $"{c.CategoryName}: severity={c.Severity.Label()}, score={c.Score}/{c.MaxScore} ({c.Percentage:0.#}%)"
            );

            // Build the actual question-answer pairs for context
            var qaDetails = new List<string>();
            foreach (var cat in phase1Categories)
            {
                foreach (var q in cat.Questions)
                {
                    string[] labels = { "Not at all", "Several days", "More than half the days", "Nearly every day" };
                    int answer = phase1Answers.TryGetValue(q.Id, out int v) ? Math.Clamp(v, 0, 3) : 0;
                    int distressScore = q.ScoreAnswer(answer);
                    string reverseNote = q.ReverseScored ? ", reverse-scored" : "";
                    qaDetails.Add($"[{cat.Name}] Q: \"{q.Text}\" → A: \"{labels[answer]}\" (distress score: {distressScore}/3{reverseNote})");
                }
            }

            string langName = LangDisplayName(lang);
            string langRule = lang == "en"
                ? ""
                : $"- CRITICAL LANGUAGE REQUIREMENT: Write all category \"name\", \"description\", \"timeFrame\", and every question \"text\" naturally in {langName}. Keep JSON property names in English.\n";

            string prompt =
                "You are MindMapAI, an empathetic clinical mental health screening AI. " +
                "A person just completed Phase 1 of their self-assessment (clinical baseline screening with PHQ-9 for Depression, GAD-7 for Anxiety, and PSS-10 for Perceived Stress). " +
                "Based on their specific answers, you must now generate Phase 2: a set of 25-30 UNIQUE, PERSONALIZED " +
                "follow-up questions that probe deeper into the areas where they showed concern.\n\n" +
                "=== PHASE 1 RESULTS ===\n" +
                $"Overall severity: {phase1Result.OverallSeverity.Label()} ({phase1Result.OverallPercentage:0.#}%)\n" +
                $"Category breakdown:\n{string.Join("\n", categoryBreakdown)}\n" +
                $"Safety concern flagged: {phase1Result.SafetyFlagTriggered}\n\n" +
                "=== THEIR ACTUAL ANSWERS ===\n" +
                string.Join("\n", qaDetails) + "\n\n" +
                "=== YOUR TASK ===\n" +
                "Generate 5-7 categories of follow-up questions. For categories where the person scored higher (more distress), " +
                "generate MORE questions (5-6) and make them DEEPER and more specific. For categories where they scored lower, " +
                "generate fewer questions (2-3) but still check in.\n\n" +
                "IMPORTANT RULES:\n" +
                "- Questions must be UNIQUE and SPECIFIC to what the user revealed, NOT generic.\n" +
                "- Reference their actual patterns (e.g., if they said they have trouble sleeping 'nearly every day', " +
                "ask about specific sleep patterns, dreams, nighttime anxiety, etc.)\n" +
                "- Include at least one category about coping mechanisms and social support.\n" +
                "- Use empathetic, warm language. These are self-assessment questions, not clinical interrogation.\n" +
                "- Each question should use the same 0-3 scale (Not at all, Several days, More than half the days, Nearly every day).\n" +
                "- Set reverseScored=true ONLY for positive/resilience questions.\n" +
                "- Set isSafetyCritical=true ONLY if asking about self-harm thoughts (max 1 such question total).\n" +
                "- The \"icon\" field MUST be a single Unicode emoji (like 😴, 😰, ⚡, 🤝, 🛡️, ❤️), NEVER an English word or icon name.\n" +
                langRule +
                "- Number question IDs sequentially starting from 1.\n\n" +
                "Return ONLY valid JSON with this structure (no markdown wrapping):\n" +
                "{ \"categories\": [ { \"name\": \"...\", \"icon\": \"😴\", \"description\": \"...\", " +
                "\"timeFrame\": \"...\", \"questions\": [ { \"id\": 1, \"text\": \"...\", " +
                "\"reverseScored\": false, \"isSafetyCritical\": false } ] } ] }";

            var payload = new
            {
                contents = new[]
                {
                    new { role = "user", parts = new[] { new { text = prompt } } }
                },
                generationConfig = new
                {
                    responseMimeType = "application/json",
                    temperature = 0.9,
                    maxOutputTokens = 4000
                }
            };

            string url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent?key={_apiKey}";
            var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync();
                Console.Error.WriteLine($"[MindMapAI Phase 2 Questions] {response.StatusCode}: {err}");
                return null;
            }

            var body = await response.Content.ReadAsStringAsync();
            string? rawJson = TryExtractCandidateText(body);

            if (string.IsNullOrWhiteSpace(rawJson)) return null;

            var parsed = JsonSerializer.Deserialize<GeneratedQuestionnaire>(StripJsonFences(rawJson), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            var validCategories = parsed?.Categories?
                .Where(c => c.Questions != null && c.Questions.Count > 0)
                .ToList();

            if (validCategories != null && validCategories.Count >= 2)
            {
                int seqId = 1;
                foreach (var cat in validCategories)
                {
                    cat.Icon = IconHelper.Resolve(cat.Icon, cat.Name);
                    foreach (var q in cat.Questions)
                    {
                        q.Id = seqId++;
                    }
                }
                return validCategories;
            }

            return null;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[MindMapAI Phase 2 Exception] {ex.Message}");
            return null;
        }
    }

    public async Task<string> GenerateInsightAsync(AssessmentResult result, string lang = "en")
    {
        if (!HasApiKey()) return RuleBasedInsight(result);

        string focusNote = string.IsNullOrWhiteSpace(result.Focus) 
            ? "" 
            : $"The assessment specifically focused on: \"{result.Focus}\". ";
        string langInst = lang == "en"
            ? ""
            : $" Write the ENTIRE insight naturally in {LangDisplayName(lang)}.";

        string prompt =
            $"A person just completed a unique mental health self-assessment on MindMapAI. " +
            focusNote +
            $"Overall severity: {result.OverallSeverity.Label()} ({result.TotalScore}/{result.MaxPossibleScore}, {result.OverallPercentage:0.#}% of max). " +
            $"Category breakdown: {string.Join(", ", result.Categories.Select(c => $"{c.CategoryName} = {c.Score}/{c.MaxScore} ({c.Severity.Label()}, {c.Percentage:0.#}%)"))}. " +
            $"Safety concern flagged: {result.SafetyFlagTriggered}. " +
            "Write a warm, detailed, personalized 4-6 sentence insight directly to this person. " +
            "Acknowledge what they're experiencing, explain the top 2 elevated areas clearly, mention any lower-scoring resilient areas, " +
            "and give 2 concrete, practical next steps tailored to their profile. Be empathetic and human, not clinical." +
            langInst;

        return await CallGeminiAsync(prompt) ?? RuleBasedInsight(result);
    }

    public async Task<string> ChatAsync(List<ChatMessage> history, string userMessage, string? assessmentContext = null, string lang = "en")
    {
        if (ContainsCrisisLanguage(userMessage)) return CrisisResponse(lang);
        if (!HasApiKey()) return RuleBasedChat(userMessage);

        // Build Gemini contents array: system context first as a user/model exchange,
        // then the full conversation history, then the new user message
        var contents = new List<object>();

        string fullSystemContext = string.IsNullOrWhiteSpace(assessmentContext)
            ? SystemContext
            : $"{SystemContext}\n\nUser's latest self-assessment record: {assessmentContext}\n" +
              "When the user asks about their assessment or summary, provide a detailed, structured walkthrough referencing their actual category scores and percentages, explaining what each domain reflects, noting strengths, and giving tailored coping steps.";

        if (lang != "en")
        {
            fullSystemContext += $"\n\nCRITICAL LANGUAGE REQUIREMENT: The user selected {LangDisplayName(lang)} as their website language. Reply completely and naturally in {LangDisplayName(lang)}.";
        }

        // Inject system context as the opening user turn + model acknowledgment
        contents.Add(new { role = "user",  parts = new[] { new { text = fullSystemContext } } });
        contents.Add(new { role = "model", parts = new[] { new { text = "Understood. I'm ready to help as MindMapAI." } } });

        // Add conversation history (last 12 non-empty turns to stay within context)
        foreach (var msg in history.Where(m => m != null && !string.IsNullOrWhiteSpace(m.Content)).TakeLast(12))
        {
            string geminiRole = msg.Role == "assistant" ? "model" : "user";
            contents.Add(new { role = geminiRole, parts = new[] { new { text = msg.Content } } });
        }

        // Add the new user message
        contents.Add(new { role = "user", parts = new[] { new { text = userMessage } } });

        return await CallGeminiContentsAsync(contents) ?? RuleBasedChat(userMessage);
    }

    public async Task<string> AnalyzeTrendAsync(List<HistorySession> sessions, string lang = "en")
    {
        if (sessions.Count < 2)
            return "Take at least two assessments to see your trend analysis here.";

        if (!HasApiKey()) return RuleBasedTrend(sessions);

        var ordered = sessions.OrderBy(s => s.Timestamp).ToList();
        string scores = string.Join(" → ", ordered.Select(s =>
            $"{s.Timestamp:dd MMM}: {s.OverallSeverity.Label()} ({s.OverallPercentage:0.#}%)"));
        string langInst = lang == "en" ? "" : $" Write the entire response naturally in {LangDisplayName(lang)}.";

        string prompt =
            $"A person has completed {sessions.Count} mental health self-assessments. " +
            $"Results over time: {scores}. " +
            "In 2-3 conversational sentences: describe whether they're improving, worsening, or stable; " +
            "acknowledge their journey warmly; give one specific, practical suggestion based on the trend. " +
            "Be encouraging and human." + langInst;

        return await CallGeminiAsync(prompt) ?? RuleBasedTrend(sessions);
    }

    public List<CopingStrategy> SuggestCopingStrategies(SeverityLevel severity) =>
        AllCopingStrategies()
            .Where(s => s.MinSeverity <= severity && s.MaxSeverity >= severity)
            .OrderBy(s => s.Order)
            .ToList();

    /// <summary>
    /// Suggests coping strategies prioritized by both overall severity and the user's highest-distress domains.
    /// </summary>
    public List<CopingStrategy> SuggestCopingStrategies(AssessmentResult result)
    {
        var topDomains = result.Categories
            .Where(c => c.Severity >= SeverityLevel.Mild || c.Percentage >= 25)
            .OrderByDescending(c => c.Percentage)
            .Take(3)
            .Select(c => c.CategoryName.ToLowerInvariant())
            .ToList();

        return AllCopingStrategies()
            .Where(s =>
                (s.MinSeverity <= result.OverallSeverity && s.MaxSeverity >= result.OverallSeverity) ||
                (result.SafetyFlagTriggered && s.TargetDomains.Contains("safety")))
            .OrderByDescending(s =>
                (result.SafetyFlagTriggered && s.TargetDomains.Contains("safety") ? 100 : 0) +
                CountDomainMatches(s.TargetDomains, topDomains))
            .ThenBy(s => s.Order)
            .ToList();
    }

    private static int CountDomainMatches(string[] targetDomains, List<string> elevatedCategories)
    {
        int score = 0;
        foreach (var cat in elevatedCategories)
        {
            foreach (var tag in targetDomains)
            {
                if (tag == "mood" && (cat.Contains("mood") || cat.Contains("depression") || cat.Contains("phq")))
                    score += 3;
                else if (tag == "anxiety" && (cat.Contains("anxiety") || cat.Contains("gad") || cat.Contains("panic")))
                    score += 3;
                else if (tag == "stress" && (cat.Contains("stress") || cat.Contains("pss") || cat.Contains("burnout")))
                    score += 3;
                else if (tag == "sleep" && cat.Contains("sleep"))
                    score += 3;
                else if (tag == "social" && (cat.Contains("social") || cat.Contains("support")))
                    score += 3;
                else if (tag == "coping" && cat.Contains("coping"))
                    score += 2;
            }
        }
        return score;
    }

    // ── Streaming chat (Server-Sent Events) ───────────────────────────────────

    /// <summary>
    /// Streams Gemini response chunks as SSE. Called by ChatController.Stream().
    /// Each yielded string is a text chunk to push to the browser.
    /// </summary>
    public async IAsyncEnumerable<string> StreamChatAsync(
        List<ChatMessage> history,
        string userMessage,
        [EnumeratorCancellation] CancellationToken ct = default,
        string? assessmentContext = null,
        string lang = "en")
    {
        if (ContainsCrisisLanguage(userMessage))
        {
            yield return CrisisResponse(lang);
            yield break;
        }

        if (!HasApiKey())
        {
            yield return RuleBasedChat(userMessage);
            yield break;
        }

        string fullSystemContext = string.IsNullOrWhiteSpace(assessmentContext)
            ? SystemContext
            : $"{SystemContext}\n\nUser's latest self-assessment record: {assessmentContext}\n" +
              "When the user asks about their assessment or summary, provide a detailed, structured walkthrough referencing their actual category scores and percentages, explaining what each domain reflects, noting strengths, and giving tailored coping steps.";

        if (lang != "en")
        {
            fullSystemContext += $"\n\nCRITICAL LANGUAGE REQUIREMENT: The user selected {LangDisplayName(lang)} as their website language. Reply completely and naturally in {LangDisplayName(lang)}.";
        }

        var contents = new List<object>();
        contents.Add(new { role = "user",  parts = new[] { new { text = fullSystemContext } } });
        contents.Add(new { role = "model", parts = new[] { new { text = "Understood. I'm ready to help as MindMapAI." } } });

        foreach (var msg in history.Where(m => m != null && !string.IsNullOrWhiteSpace(m.Content)).TakeLast(12))
        {
            string geminiRole = msg.Role == "assistant" ? "model" : "user";
            contents.Add(new { role = geminiRole, parts = new[] { new { text = msg.Content } } });
        }
        contents.Add(new { role = "user", parts = new[] { new { text = userMessage } } });

        var payload = new
        {
            contents,
            generationConfig = new { maxOutputTokens = 4096, temperature = 0.85 }
        };

        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:streamGenerateContent?alt=sse&key={_apiKey}";

        // Fetch the stream outside of try/catch so we can yield inside the loop
        using HttpResponseMessage? response = await FetchStreamAsync(url, payload, ct);
        if (response == null)
        {
            yield return RuleBasedChat(userMessage);
            yield break;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new System.IO.StreamReader(stream);

        while (!ct.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(ct);
            if (line == null) break;
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!line.StartsWith("data: ")) continue;

            string data = line["data: ".Length..];
            if (data == "[DONE]") break;

            string? chunk = ExtractTextChunk(data);
            if (!string.IsNullOrEmpty(chunk))
                yield return chunk;
        }
    }

    private async Task<HttpResponseMessage?> FetchStreamAsync(string url, object payload, CancellationToken ct)
    {
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(ct);
                Console.Error.WriteLine($"[MindMapAI Stream] {response.StatusCode}: {err}");
                return null;
            }
            return response;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[MindMapAI Stream] Exception: {ex.Message}");
            return null;
        }
    }

    // ── Gemini native API helpers ─────────────────────────────────────────────

    /// <summary>Simple single-turn call (for insight and trend).</summary>
    private async Task<string?> CallGeminiAsync(string prompt)
    {
        var contents = new[]
        {
            new { role = "user", parts = new[] { new { text = prompt } } }
        };
        return await CallGeminiContentsAsync(contents);
    }

    /// <summary>Multi-turn call with a pre-built contents array.</summary>
    private async Task<string?> CallGeminiContentsAsync(IEnumerable<object> contents)
    {
        try
        {
            var payload = new
            {
                contents,
                generationConfig = new { maxOutputTokens = 4096, temperature = 0.85 }
            };

            string url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent?key={_apiKey}";
            var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync();
                Console.Error.WriteLine($"[MindMapAI] Gemini {response.StatusCode}: {err}");
                return null;
            }

            var body = await response.Content.ReadAsStringAsync();
            return TryExtractCandidateText(body)?.Trim();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[MindMapAI] Exception: {ex.Message}");
            return null;
        }
    }

    private static string? ExtractTextChunk(string sseData)
    {
        return TryExtractCandidateText(sseData);
    }

    private static string? TryExtractCandidateText(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("candidates", out var candidates) ||
                candidates.ValueKind != JsonValueKind.Array ||
                candidates.GetArrayLength() == 0)
            {
                return null;
            }

            var first = candidates[0];
            if (!first.TryGetProperty("content", out var content) ||
                !content.TryGetProperty("parts", out var parts) ||
                parts.ValueKind != JsonValueKind.Array ||
                parts.GetArrayLength() == 0)
            {
                return null;
            }

            var sb = new StringBuilder();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("thought", out var thoughtEl) && thoughtEl.ValueKind == JsonValueKind.True)
                    continue;
                if (part.TryGetProperty("text", out var textEl))
                    sb.Append(textEl.GetString());
            }

            return sb.Length > 0 ? sb.ToString() : null;
        }
        catch { return null; }
    }

    private static string StripJsonFences(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            int firstNewline = trimmed.IndexOf('\n');
            if (firstNewline >= 0)
                trimmed = trimmed[(firstNewline + 1)..];
            int lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (lastFence >= 0)
                trimmed = trimmed[..lastFence];
        }
        return trimmed.Trim();
    }

    // ── Utilities ─────────────────────────────────────────────────────────────

    private bool HasApiKey() =>
        !string.IsNullOrWhiteSpace(_apiKey) &&
        _apiKey != "YOUR_GEMINI_API_KEY_HERE" &&
        _apiKey != "YOUR_API_KEY_HERE";

    private static bool ContainsCrisisLanguage(string msg)
    {
        msg = msg.ToLowerInvariant();
        string[] triggers = [
            "kill myself", "end my life", "ending my life", "take my own life",
            "suicide", "want to die", "hurt myself", "self harm", "self-harm",
            "not worth living", "better off dead", "end it all", "no reason to live",
            "don't want to wake up", "do not want to wake up", "can't go on", "cannot go on"
        ];
        return triggers.Any(t => msg.Contains(t));
    }

    private static string LangDisplayName(string? lang) => TranslationService.NormalizeLang(lang) switch
    {
        "hi" => "Hindi (हिन्दी, Devanagari script)",
        "pa" => "Punjabi (ਪੰਜਾਬੀ, Gurmukhi script)",
        "te" => "Telugu (తెలుగు, Telugu script)",
        "mr" => "Marathi (मराठी, Devanagari script)",
        "ml" => "Malayalam (മലയാളം, Malayalam script)",
        _    => "English"
    };

    private static string CrisisResponse(string lang = "en") => TranslationService.NormalizeLang(lang) switch
    {
        "hi" => "आपने जो साझा किया है, उसे लेकर मैं वास्तव में चिंतित हूँ — आप अकेले नहीं हैं। कृपया अभी मदद लें: **Tele-MANAS: 14416**, **iCall: 9152987821**, या **AASRA: 9820466627** (24/7) पर कॉल करें। आपात स्थिति में **112** डायल करें। आपका जीवन महत्वपूर्ण है।",
        "pa" => "ਤੁਸੀਂ ਜੋ ਸਾਂਝਾ ਕੀਤਾ ਹੈ, ਉਸ ਬਾਰੇ ਮੈਂ ਬਹੁਤ ਚਿੰਤਤ ਹਾਂ — ਤੁਸੀਂ ਇਕੱਲੇ ਨਹੀਂ ਹੋ। ਕਿਰਪਾ ਕਰਕੇ ਹੁਣੇ ਮਦਦ ਲਓ: **Tele-MANAS: 14416**, **iCall: 9152987821**, ਜਾਂ **AASRA: 9820466627** (24/7) 'ਤੇ ਕਾਲ ਕਰੋ। ਤੁਰੰਤ ਖਤਰੇ ਵਿੱਚ **112** 'ਤੇ ਕਾਲ ਕਰੋ। ਤੁਸੀਂ ਮਹੱਤਵਪੂਰਨ ਹੋ।",
        "te" => "మీరు పంచుకున్న విషయంపై నాకు చాలా ఆందోళనగా ఉంది — మీరు ఒంటరిగా లేరు. దయచేసి వెంటనే సహాయం తీసుకోండి: **Tele-MANAS: 14416**, **iCall: 9152987821**, లేదా **AASRA: 9820466627** (24/7)కు కాల్ చేయండి. అత్యవసర పరిస్థితిలో **112**కు కాల్ చేయండి.",
        "mr" => "तुम्ही जे सांगितले त्याबद्दल मला खूप काळजी वाटत आहे — तुम्ही एकटे नाही आहात. कृपया आत्ताच मदत घ्या: **Tele-MANAS: 14416**, **iCall: 9152987821**, किंवा **AASRA: 9820466627** (24/7) वर कॉल करा. तात्काळ मदतीसाठी **112** वर कॉल करा.",
        "ml" => "നിങ്ങൾ പങ്കുവെച്ച കാര്യത്തിൽ എനിക്ക് വലിയ ആശങ്കയുണ്ട് — നിങ്ങൾ ഒറ്റയ്ക്കല്ല. ദയവായി ഉടൻ സഹായം തേടുക: **Tele-MANAS: 14416**, **iCall: 9152987821**, അല്ലെങ്കിൽ **AASRA: 9820466627** (24/7) വിളിക്കുക. അടിയന്തിര സാഹചര്യത്തിൽ **112** വിളിക്കുക.",
        _    => "I'm really concerned about what you've shared, and I want you to know you're not alone. " +
                "Please reach out right now — call **Tele-MANAS: 14416**, **iCall: 9152987821** (Mon–Sat 8am–10pm), or " +
                "**AASRA: 9820466627** (24/7). If you're in immediate danger, call **112**. " +
                "You matter, and there are people who want to help you through this."
    };

    // ── Rule-based fallbacks (only used when no API key) ─────────────────────

    private static string RuleBasedInsight(AssessmentResult result)
    {
        string worst = result.Categories.OrderByDescending(c => c.Percentage).FirstOrDefault()?.CategoryName ?? "overall wellbeing";
        return result.OverallSeverity switch
        {
            SeverityLevel.Minimal =>
                $"You're in a good place right now — keep investing in the habits that support you. " +
                $"Your {worst} area is worth a moment of reflection even so. Regular check-ins help you stay ahead.",
            SeverityLevel.Mild =>
                $"You're showing some mild signs of distress, particularly around {worst}. " +
                "Small daily habits — a short walk, slow breathing, one honest conversation — can shift things meaningfully.",
            SeverityLevel.Moderate =>
                $"Your results point to moderate distress, especially in {worst}. " +
                "It would really help to talk to someone you trust or a counsellor. You don't have to carry this alone.",
            SeverityLevel.ModeratelySevere =>
                $"Moderately severe distress shows up most in {worst}. " +
                "Please reach out to a mental health professional soon — help is available and what you feel is treatable.",
            SeverityLevel.Severe =>
                "Your results indicate severe distress. Please seek professional support as soon as possible. " +
                "If you feel unsafe right now, contact a crisis line — you matter.",
            _ => "Thank you for completing your assessment. Please reach out for support if you need it."
        };
    }

    private static string RuleBasedChat(string message)
    {
        // Used when no API key is configured or if the Gemini call fails.
        message = message.ToLowerInvariant();
        if (message.Contains("anxious") || message.Contains("anxiety") || message.Contains("panic"))
            return "Anxiety is very common and very manageable. Try box breathing right now: in for 4, hold 4, out for 4, hold 4. If it's affecting your daily life, a therapist can make a huge difference. Would you like more techniques?";
        if (message.Contains("sad") || message.Contains("depressed") || message.Contains("hopeless"))
            return "I'm sorry you're feeling this way. Depression is real and not your fault. Talking to a doctor or counsellor is one of the most effective steps — you don't have to feel this way forever.";
        if (message.Contains("stress") || message.Contains("overwhelm") || message.Contains("burnout"))
            return "Feeling overwhelmed is your mind signalling it needs recovery time. Try breaking things into one small step, and build in 10 quiet minutes today. What's the main thing weighing on you right now?";
        if (message.Contains("sleep") || message.Contains("insomnia") || message.Contains("tired"))
            return "Sleep and mental health are deeply linked. A consistent sleep and wake time, even on weekends, is the single most impactful change. Would you like a few more evidence-based tips?";
        if (message.Contains("hello") || message.Contains("hi") || message.Contains("hey"))
            return "Hello! I'm MindMapAI, your mental wellness companion. What's on your mind today? You can share anything — I'm here to listen and help.";
        return "Thank you for sharing that. I'm here with you. Can you tell me a bit more about what you're experiencing? I want to make sure I understand so I can actually help.";
    }

    private static string RuleBasedTrend(List<HistorySession> sessions)
    {
        var ordered = sessions.OrderBy(s => s.Timestamp).ToList();
        double delta = ordered.Last().OverallPercentage - ordered.First().OverallPercentage;
        string dir = delta < -10 ? "improving" : delta > 10 ? "showing increased distress" : "relatively stable";
        return $"Across {sessions.Count} assessments your scores are {dir}. " +
               $"Most recent: {ordered.Last().OverallSeverity.Label()} ({ordered.Last().OverallPercentage:0.#}%). " +
               (delta > 10 ? "It may be a good time to speak with a professional." : "Keep up these regular check-ins.");
    }

    // ── Coping strategies ─────────────────────────────────────────────────────

    private static List<CopingStrategy> AllCopingStrategies() => new()
    {
        new("Box Breathing",               "In 4s, hold 4s, out 4s, hold 4s — repeat 4 times.",                        "🌬️", SeverityLevel.Minimal, SeverityLevel.Severe, 1, new[] { "anxiety", "stress", "general" }),
        new("5-Minute Walk",               "Even a short walk outside lifts mood and reduces cortisol.",               "🚶", SeverityLevel.Minimal, SeverityLevel.Severe, 2, new[] { "mood", "stress", "general" }),
        new("Gratitude Journal",           "Write three things you're grateful for before bed.",                       "📓", SeverityLevel.Minimal, SeverityLevel.Moderate, 3, new[] { "mood", "general" }),
        new("Progressive Muscle Relax",    "Tense then release each muscle group from toes to head.",                  "💪", SeverityLevel.Mild, SeverityLevel.Severe, 4, new[] { "anxiety", "stress", "sleep" }),
        new("5-4-3-2-1 Grounding",         "Name 5 things you see, 4 hear, 3 touch, 2 smell, 1 taste.",               "🎯", SeverityLevel.Mild, SeverityLevel.Severe, 5, new[] { "anxiety", "stress" }),
        new("Micro-Task Chunking",         "Break overwhelming responsibilities into one tiny 5-minute action.",       "🧩", SeverityLevel.Mild, SeverityLevel.Severe, 6, new[] { "stress", "coping" }),
        new("Reach Out",                   "Message or call one supportive person today.",                             "📱", SeverityLevel.Mild, SeverityLevel.Severe, 7, new[] { "mood", "social", "general" }),
        new("Sleep Wind-Down Routine",     "Dim screens 45 minutes before bed and do 5 minutes of slow breathing.",    "🌙", SeverityLevel.Mild, SeverityLevel.Severe, 8, new[] { "sleep", "anxiety" }),
        new("Limit Social Media",          "Cap passive scrolling at 20 min/day.",                                     "📵", SeverityLevel.Minimal, SeverityLevel.ModeratelySevere, 9, new[] { "sleep", "stress", "coping" }),
        new("Consistent Sleep Schedule",   "Same bedtime and wake-up time every day.",                                 "😴", SeverityLevel.Minimal, SeverityLevel.Severe, 10, new[] { "sleep", "mood" }),
        new("Seek Professional Help",      "Book an appointment with a counsellor, therapist, or GP.",                 "🩺", SeverityLevel.Moderate, SeverityLevel.Severe, 11, new[] { "mood", "anxiety", "stress", "general" }),
        new("Crisis Line",                 "Tele-MANAS: 14416 · iCall: 9152987821 · AASRA: 9820466627",                "🆘", SeverityLevel.ModeratelySevere, SeverityLevel.Severe, 12, new[] { "safety" }),
    };
}

public record CopingStrategy(
    string Title, string Description, string Icon,
    SeverityLevel MinSeverity, SeverityLevel MaxSeverity, int Order,
    string[]? TargetDomains = null)
{
    public string[] TargetDomains { get; init; } = TargetDomains ?? Array.Empty<string>();
}

internal class GeneratedQuestionnaire
{
    public List<QuestionCategory> Categories { get; set; } = new();
}
