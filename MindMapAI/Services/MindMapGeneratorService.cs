namespace MindMapAI.Services;

using MindMapAI.Models;

/// <summary>
/// Generates structured mental health mind map hierarchies.
/// Translates quantitative screening results and qualitative AI insights
/// into interactive visual nodes for personalized guidance.
/// </summary>
public class MindMapGeneratorService
{
    public MindMapNode GenerateFromAssessment(AssessmentResult result, List<CopingStrategy> copingStrategies, string lang = "en")
    {
        var L = GetMindMapLabels(lang);
        string sevLabel = LocalizeSeverity(result.OverallSeverity, lang);
        var root = new MindMapNode
        {
            Id = "root",
            Title = L.MyStatus,
            Subtitle = $"{sevLabel} ({result.OverallPercentage:0.#}%)",
            Description = result.AiInsight ?? $"Holistic evaluation across {result.Categories.Count} clinically-informed screening areas.",
            Icon = "🧠",
            Color = result.OverallSeverity.ColorHex(),
            Type = "root",
            Badge = sevLabel
        };

        // Branch 1: Self-Identified Indicators
        var statusBranch = new MindMapNode
        {
            Id = "indicators",
            Title = L.Indicators,
            Subtitle = $"{result.Categories.Count}",
            Icon = "📊",
            Color = "#3a7482",
            Type = "category"
        };

        foreach (var cat in result.Categories)
        {
            string catSev = LocalizeSeverity(cat.Severity, lang);
            var catNode = new MindMapNode
            {
                Id = $"cat_{cat.CategoryName.Replace(" ", "_").Replace("&", "and")}",
                Title = cat.CategoryName,
                Subtitle = $"{cat.Score} / {cat.MaxScore} ({cat.Percentage:0.#}%)",
                Description = $"{L.Severity}: {catSev}.",
                Icon = cat.SafeIcon(),
                Color = cat.Severity.ColorHex(),
                Badge = catSev,
                Type = "status"
            };
            statusBranch.Children.Add(catNode);
        }
        root.Children.Add(statusBranch);

        // Branch 2: Personalized Guidance & Action Plan
        var guidanceBranch = new MindMapNode
        {
            Id = "guidance",
            Title = L.Guidance,
            Subtitle = sevLabel,
            Icon = "🛠️",
            Color = "#5ca074",
            Type = "category"
        };

        foreach (var strategy in copingStrategies.Take(5))
        {
            guidanceBranch.Children.Add(new MindMapNode
            {
                Id = $"strat_{strategy.Order}",
                Title = strategy.Title,
                Subtitle = L.CopingSub,
                Description = strategy.Description,
                Icon = strategy.Icon,
                Color = "#5ca074",
                Type = "guidance"
            });
        }
        root.Children.Add(guidanceBranch);

        // Branch 3: Support Resources & Helplines
        var supportBranch = new MindMapNode
        {
            Id = "support",
            Title = L.Support,
            Subtitle = result.SafetyFlagTriggered ? L.SafetyFlag : L.Support247,
            Icon = "🆘",
            Color = result.SafetyFlagTriggered ? "#c0504d" : "#4f8f9d",
            Type = "resource",
            Badge = result.SafetyFlagTriggered ? L.Urgent : null
        };

        supportBranch.Children.Add(new MindMapNode
        {
            Id = "telemanas",
            Title = "Tele-MANAS (Govt of India)",
            Subtitle = "14416 / 1800 891 4416",
            Description = "National Tele Mental Health Programme of India. Free, confidential 24/7 counseling in 20+ languages.",
            Icon = "📞",
            Color = "#3a7482",
            Type = "resource"
        });

        supportBranch.Children.Add(new MindMapNode
        {
            Id = "icall",
            Title = "iCall Helpline (TISS)",
            Subtitle = "9152987821",
            Description = "Mon–Sat 8am–10pm. Free psychological telephone and email counseling support by trained professionals.",
            Icon = "📱",
            Color = "#3a7482",
            Type = "resource"
        });

        supportBranch.Children.Add(new MindMapNode
        {
            Id = "aasra",
            Title = "AASRA 24/7 Crisis Line",
            Subtitle = "9820466627",
            Description = "24-hour voluntary, non-judgmental and confidential helpline for suicide prevention and severe emotional distress.",
            Icon = "🤝",
            Color = "#c0504d",
            Type = "resource"
        });

        supportBranch.Children.Add(new MindMapNode
        {
            Id = "professional",
            Title = "Professional Therapy",
            Subtitle = "Consult a Licensed Clinician",
            Description = "Speaking with a clinical psychologist, psychiatrist, or licensed counselor offers evidence-based, long-term intervention.",
            Icon = "🩺",
            Color = "#7ea97c",
            Type = "action"
        });

        root.Children.Add(supportBranch);

        return root;
    }

    public MindMapNode GenerateDefaultKnowledgeGraph(string lang = "en")
    {
        var L = GetMindMapLabels(lang);
        var root = new MindMapNode
        {
            Id = "root_knowledge",
            Title = L.FrameworkTitle,
            Subtitle = L.FrameworkSub,
            Description = "Explore the relationship between early self-assessment indicators, evidence-informed guidance, and timely support interventions.",
            Icon = "🧠",
            Color = "#4f8f9d",
            Type = "root",
            Badge = L.FrameworkBadge
        };

        // Branch 1: Self-Assessment Domains
        var domains = new MindMapNode
        {
            Id = "domains",
            Title = "Screening Domains",
            Subtitle = "Clinically-informed assessments",
            Icon = "📋",
            Color = "#3a7482",
            Type = "category"
        };

        domains.Children.Add(new MindMapNode
        {
            Id = "domain_mood",
            Title = "Mood & Depression (PHQ-9)",
            Subtitle = "Anhedonia, low mood, sleep & energy",
            Description = "Measures frequency of depressive symptoms, lack of interest, persistent fatigue, and critical safety checkpoints.",
            Icon = "😔",
            Color = "#5ca074",
            Type = "status"
        });

        domains.Children.Add(new MindMapNode
        {
            Id = "domain_anxiety",
            Title = "Anxiety & Worry (GAD-7)",
            Subtitle = "Excessive worry, tension & restlessness",
            Description = "Screens for generalized anxiety, uncontrollable worry, somatic restlessness, and panic vulnerability.",
            Icon = "😰",
            Color = "#7ea97c",
            Type = "status"
        });

        domains.Children.Add(new MindMapNode
        {
            Id = "domain_stress",
            Title = "Perceived Stress (PSS)",
            Subtitle = "Overwhelm & sense of control",
            Description = "Evaluates feelings of unpredictability, task overload, and ability to handle unexpected daily life demands.",
            Icon = "🤯",
            Color = "#d9884a",
            Type = "status"
        });

        domains.Children.Add(new MindMapNode
        {
            Id = "domain_wellbeing",
            Title = "Lifestyle & Wellbeing",
            Subtitle = "Sleep, connection & vitality",
            Description = "Reverse-scored resilience items evaluating social connection, waking energy, optimism, and daily self-care routines.",
            Icon = "🌱",
            Color = "#5ca074",
            Type = "status"
        });

        root.Children.Add(domains);

        // Branch 2: Guidance & Interventions
        var interventions = new MindMapNode
        {
            Id = "interventions",
            Title = "Personalized Guidance",
            Subtitle = "Evidence-based coping practices",
            Icon = "🛠️",
            Color = "#5ca074",
            Type = "category"
        };

        interventions.Children.Add(new MindMapNode
        {
            Id = "interv_somatic",
            Title = "Somatic Regulation",
            Subtitle = "Nervous system calming",
            Description = "Box Breathing (4-4-4-4), 5-4-3-2-1 Sensory Grounding, and Progressive Muscle Relaxation to lower acute adrenaline.",
            Icon = "🌬️",
            Color = "#5ca074",
            Type = "guidance"
        });

        interventions.Children.Add(new MindMapNode
        {
            Id = "interv_cognitive",
            Title = "Cognitive & Habitual",
            Subtitle = "Reframing & pacing",
            Description = "Micro-task chunking to counter overwhelm, gratitude journaling before sleep, and limiting passive doomscrolling.",
            Icon = "📓",
            Color = "#7ea97c",
            Type = "guidance"
        });

        interventions.Children.Add(new MindMapNode
        {
            Id = "interv_social",
            Title = "Social & Lifestyle",
            Subtitle = "Restoring human connection",
            Description = "Reaching out to trusted friends, daily 15-minute nature walks, and anchoring circadian sleep-wake cycles.",
            Icon = "🚶",
            Color = "#4f8f9d",
            Type = "guidance"
        });

        root.Children.Add(interventions);

        // Branch 3: Support Channels
        var channels = new MindMapNode
        {
            Id = "channels",
            Title = "Support & Helplines",
            Subtitle = "Multi-tier assistance network",
            Icon = "🆘",
            Color = "#3a7482",
            Type = "resource"
        };

        channels.Children.Add(new MindMapNode
        {
            Id = "chan_telemanas",
            Title = "Tele-MANAS India",
            Subtitle = "14416 (24/7 Toll-Free)",
            Description = "Government tele-mental health service offering free, round-the-clock professional psychological counseling.",
            Icon = "📞",
            Color = "#3a7482",
            Type = "resource"
        });

        channels.Children.Add(new MindMapNode
        {
            Id = "chan_icall",
            Title = "iCall (TISS)",
            Subtitle = "9152987821",
            Description = "Psychosocial counselling helpline operated by Tata Institute of Social Sciences.",
            Icon = "📱",
            Color = "#3a7482",
            Type = "resource"
        });

        channels.Children.Add(new MindMapNode
        {
            Id = "chan_therapy",
            Title = "Professional Therapy",
            Subtitle = "Psychologists & Psychiatrists",
            Description = "Structured cognitive behavioral therapy (CBT) and clinical interventions for moderate-to-severe symptoms.",
            Icon = "🩺",
            Color = "#7ea97c",
            Type = "action"
        });

        root.Children.Add(channels);

        return root;
    }

    private sealed record MindMapLabels(
        string MyStatus, string Indicators, string Guidance, string CopingSub,
        string Support, string SafetyFlag, string Support247, string Urgent,
        string Severity, string FrameworkTitle, string FrameworkSub, string FrameworkBadge);

    private static MindMapLabels GetMindMapLabels(string lang) => TranslationService.NormalizeLang(lang) switch
    {
        "hi" => new("मेरी मानसिक स्वास्थ्य स्थिति", "स्व-पहचाने गए संकेत", "व्यक्तिगत मार्गदर्शन", "सहायक तकनीक",
            "सहायता और हस्तक्षेप", "सुरक्षा चेतावनी सक्रिय", "24/7 उपलब्ध संसाधन", "तत्काल ध्यान",
            "पहचानी गई गंभीरता", "मानसिक स्वास्थ्य और कल्याण मानचित्र", "स्व-पहचान और सहायता संरचना", "फ्रेमवर्क"),
        "pa" => new("ਮੇਰੀ ਮਾਨਸਿਕ ਸਿਹਤ ਸਥਿਤੀ", "ਸਵੈ-ਪਛਾਣੇ ਸੰਕੇਤ", "ਨਿੱਜੀ ਮਾਰਗਦਰਸ਼ਨ", "ਸਹਾਇਕ ਤਕਨੀਕ",
            "ਸਹਾਇਤਾ ਅਤੇ ਦਖਲ", "ਸੁਰੱਖਿਆ ਸੰਕੇਤ ਸਰਗਰਮ", "24/7 ਉਪਲਬਧ ਸਰੋਤ", "ਤੁਰੰਤ ਧਿਆਨ",
            "ਪਛਾਣੀ ਗਈ ਗੰਭੀਰਤਾ", "ਮਾਨਸਿਕ ਸਿਹਤ ਅਤੇ ਤੰਦਰੁਸਤੀ ਨਕਸ਼ਾ", "ਸਵੈ-ਪਛਾਣ ਅਤੇ ਸਹਾਇਤਾ ਢਾਂਚਾ", "ਫਰੇਮਵਰਕ"),
        "te" => new("నా మానసిక ఆరోగ్య స్థితి", "స్వీయ-గుర్తించిన సూచికలు", "వ్యక్తిగత మార్గదర్శకత్వం", "ఉపశమన పద్ధతి",
            "సహాయం & మద్దతు", "భద్రతా హెచ్చరిక", "24/7 అందుబాటులో", "తక్షణ శ్రద్ధ",
            "గుర్తించిన తీవ్రత", "మానసిక ఆరోగ్య & సంక్షేమ మ్యాప్", "స్వీయ-గుర్తింపు & సహాయ నిర్మాణం", "ఫ్రేమ్‌వర్క్"),
        "mr" => new("माझी मानसिक आरोग्य स्थिती", "स्व-ओळखलेले संकेत", "वैयक्तिक मार्गदर्शन", "मदतीचे तंत्र",
            "मदत आणि हस्तक्षेप", "सुरक्षा सूचना सक्रिय", "24/7 उपलब्ध संसाधने", "तातडीचे लक्ष",
            "ओळखलेली तीव्रता", "मानसिक आरोग्य आणि कल्याण नकाशा", "स्व-ओळख आणि मदत रचना", "आराखडा"),
        "ml" => new("എന്റെ മാനസികാരോഗ്യ നില", "സ്വയം തിരിച്ചറിഞ്ഞ സൂചകങ്ങൾ", "വ്യക്തിഗത മാർഗ്ഗനിർദ്ദേശം", "പരിഹാര മാർഗ്ഗം",
            "പിന്തുണയും സഹായവും", "സുരക്ഷാ മുന്നറിയിപ്പ്", "24/7 ലഭ്യമായ വിഭവങ്ങൾ", "അടിയന്തിര ശ്രദ്ധ",
            "തിരിച്ചറിഞ്ഞ തീവ്രത", "മാനസികാരോഗ്യ & ക്ഷേമ മാപ്പ്", "സ്വയം-തിരിച്ചറിയൽ ഘടന", "ഫ്രെയിംവർക്ക്"),
        _    => new("My Mental Health Status", "Self-Identified Indicators", "Personalized Guidance", "Coping Technique",
            "Support & Intervention", "Safety Flag Triggered", "24/7 Accessible Resources", "Urgent Attention",
            "Identified Severity", "Mental Health & Wellbeing Map", "Self-Identification & Support Architecture", "Framework")
    };

    private static string LocalizeSeverity(SeverityLevel s, string lang) => TranslationService.NormalizeLang(lang) switch
    {
        "hi" => s switch { SeverityLevel.Minimal => "न्यूनतम", SeverityLevel.Mild => "हल्का", SeverityLevel.Moderate => "मध्यम", SeverityLevel.ModeratelySevere => "मध्यम से गंभीर", SeverityLevel.Severe => "गंभीर", _ => s.Label() },
        "pa" => s switch { SeverityLevel.Minimal => "ਘੱਟੋ-ਘੱਟ", SeverityLevel.Mild => "ਹਲਕਾ", SeverityLevel.Moderate => "ਦਰਮਿਆਨਾ", SeverityLevel.ModeratelySevere => "ਦਰਮਿਆਨਾ ਤੋਂ ਗੰਭੀਰ", SeverityLevel.Severe => "ਗੰਭੀਰ", _ => s.Label() },
        "te" => s switch { SeverityLevel.Minimal => "అతి తక్కువ", SeverityLevel.Mild => "స్వల్ప", SeverityLevel.Moderate => "మధ్యస్థ", SeverityLevel.ModeratelySevere => "మధ్యస్థ నుండి తీవ్రమైన", SeverityLevel.Severe => "తీవ్రమైన", _ => s.Label() },
        "mr" => s switch { SeverityLevel.Minimal => "अत्यल्प", SeverityLevel.Mild => "सौम्य", SeverityLevel.Moderate => "मध्यम", SeverityLevel.ModeratelySevere => "मध्यम ते गंभीर", SeverityLevel.Severe => "गंभीर", _ => s.Label() },
        "ml" => s switch { SeverityLevel.Minimal => "ഏറ്റവും കുറവ്", SeverityLevel.Mild => "നേരിയത്", SeverityLevel.Moderate => "മിതമായത്", SeverityLevel.ModeratelySevere => "മിതമായതിൽ നിന്നും കഠിനം", SeverityLevel.Severe => "കഠിനമായത്", _ => s.Label() },
        _    => s.Label()
    };
}
