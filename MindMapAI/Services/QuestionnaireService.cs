using MindMapAI.Models;

namespace MindMapAI.Services;

/// <summary>
/// Provides baseline screening questions (Phase 1) and fallback Phase 2 questions.
/// Phase 2 AI-generated questions are handled by MindMapAIService.
/// </summary>
public class QuestionnaireService
{
    private static readonly Random Rnd = new();

    /// <summary>
    /// Phase 1: Fixed baseline screening questions using validated clinical instruments:
    /// - PHQ-9 (Patient Health Questionnaire - 9 items for Depression)
    /// - GAD-7 (Generalized Anxiety Disorder - 7 items for Anxiety)
    /// - PSS-10 (Perceived Stress Scale - 10 items for Stress)
    /// Total: 26 standardized screening questions.
    /// </summary>
    public List<QuestionCategory> GetBaselineQuestions()
    {
        int id = 1;
        return new List<QuestionCategory>
        {
            new QuestionCategory
            {
                Name = "Depression Screening (PHQ-9)",
                Icon = "😔",
                Description = "Clinically-validated screening for depressive symptoms, mood regulation, sleep, and vitality.",
                TimeFrame = "Over the past two weeks, how often have you been bothered by any of the following problems?",
                Questions = new List<Question>
                {
                    new() { Id = id++, Text = "Little interest or pleasure in doing things you usually enjoy", ReverseScored = false },
                    new() { Id = id++, Text = "Feeling down, depressed, or hopeless", ReverseScored = false },
                    new() { Id = id++, Text = "Trouble falling or staying asleep, or sleeping too much", ReverseScored = false },
                    new() { Id = id++, Text = "Feeling tired or having little energy throughout the day", ReverseScored = false },
                    new() { Id = id++, Text = "Poor appetite or overeating", ReverseScored = false },
                    new() { Id = id++, Text = "Feeling bad about yourself — or that you are a failure or have let yourself or your family down", ReverseScored = false },
                    new() { Id = id++, Text = "Trouble concentrating on things, such as reading, studying, or watching television", ReverseScored = false },
                    new() { Id = id++, Text = "Moving or speaking so slowly that other people noticed, or being so fidgety/restless that you moved around much more than usual", ReverseScored = false },
                    new() { Id = id++, Text = "Thoughts that you would be better off not being here, or of hurting yourself in some way", ReverseScored = false, IsSafetyCritical = true }
                }
            },
            new QuestionCategory
            {
                Name = "Anxiety Screening (GAD-7)",
                Icon = "😰",
                Description = "Clinically-validated screening for generalized anxiety, uncontrollable worry, and somatic tension.",
                TimeFrame = "Over the past two weeks, how often have you been bothered by the following problems?",
                Questions = new List<Question>
                {
                    new() { Id = id++, Text = "Feeling nervous, anxious, or on edge", ReverseScored = false },
                    new() { Id = id++, Text = "Not being able to stop or control worrying", ReverseScored = false },
                    new() { Id = id++, Text = "Worrying too much about different things in your life", ReverseScored = false },
                    new() { Id = id++, Text = "Trouble relaxing or unwinding", ReverseScored = false },
                    new() { Id = id++, Text = "Being so restless that it is hard to sit still", ReverseScored = false },
                    new() { Id = id++, Text = "Becoming easily annoyed, irritated, or short-tempered", ReverseScored = false },
                    new() { Id = id++, Text = "Feeling afraid, as if something awful might happen", ReverseScored = false }
                }
            },
            new QuestionCategory
            {
                Name = "Perceived Stress (PSS-10)",
                Icon = "🤯",
                Description = "Clinically-validated scale assessing perceived unpredictability, overload, and coping ability.",
                TimeFrame = "In the past month, how often have you…",
                Questions = new List<Question>
                {
                    new() { Id = id++, Text = "Been upset because of something that happened unexpectedly", ReverseScored = false },
                    new() { Id = id++, Text = "Felt that you were unable to control the important things in your life", ReverseScored = false },
                    new() { Id = id++, Text = "Felt nervous, anxious, and stressed by everyday demands", ReverseScored = false },
                    new() { Id = id++, Text = "Felt confident about your ability to handle your personal problems", ReverseScored = true },
                    new() { Id = id++, Text = "Felt that things were going your way and according to plan", ReverseScored = true },
                    new() { Id = id++, Text = "Found that you could not cope with all the things that you had to do", ReverseScored = false },
                    new() { Id = id++, Text = "Been able to control irritations and frustrations in your life", ReverseScored = true },
                    new() { Id = id++, Text = "Felt that you were on top of things and in command of your routine", ReverseScored = true },
                    new() { Id = id++, Text = "Been angered because of things that happened outside of your control", ReverseScored = false },
                    new() { Id = id++, Text = "Felt difficulties were piling up so high that you could not overcome them", ReverseScored = false }
                }
            }
        };
    }

    /// <summary>
    /// Phase 2 fallback: When AI generation fails, generate follow-up questions
    /// weighted toward categories where the user showed more distress.
    /// </summary>
    public List<QuestionCategory> GeneratePhase2Fallback(AssessmentResult phase1Result)
    {
        int id = 1;

        // Determine which areas need deeper probing based on Phase 1 severity
        var catSeverities = phase1Result.Categories
            .ToDictionary(c => c.CategoryName, c => c.Severity);

        var categories = new List<QuestionCategory>();

        // Mood deep-dive (more questions if higher severity)
        var moodSeverity = catSeverities.FirstOrDefault(kvp => kvp.Key.Contains("Depression") || kvp.Key.Contains("Mood") || kvp.Key.Contains("PHQ")).Value;
        int moodCount = moodSeverity >= SeverityLevel.Moderate ? 6 : 3;
        categories.Add(BuildPhase2Mood(ref id, moodCount));

        // Anxiety deep-dive
        var anxSeverity = catSeverities.FirstOrDefault(kvp => kvp.Key.Contains("Anxiety") || kvp.Key.Contains("GAD")).Value;
        int anxCount = anxSeverity >= SeverityLevel.Moderate ? 6 : 3;
        categories.Add(BuildPhase2Anxiety(ref id, anxCount));

        // Stress deep-dive
        var stressSeverity = catSeverities.FirstOrDefault(kvp => kvp.Key.Contains("Stress") || kvp.Key.Contains("PSS")).Value;
        int stressCount = stressSeverity >= SeverityLevel.Moderate ? 5 : 3;
        categories.Add(BuildPhase2Stress(ref id, stressCount));

        // Sleep & Physical Health (always relevant)
        categories.Add(BuildPhase2Sleep(ref id));

        // Social & Relationships
        categories.Add(BuildPhase2Social(ref id));

        // Coping & Self-Care
        categories.Add(BuildPhase2Coping(ref id));

        return categories;
    }

    private static QuestionCategory BuildPhase2Mood(ref int id, int count)
    {
        var pool = new List<string>
        {
            "Feeling emotionally numb or disconnected from things happening around you",
            "Crying more than usual or feeling the urge to cry for no clear reason",
            "Persistent feelings of guilt, shame, or self-blame",
            "Difficulty experiencing positive emotions like happiness or excitement",
            "Feeling that your mood swings are unpredictable or hard to control",
            "Loss of motivation to pursue goals or activities that matter to you",
            "Feeling trapped in a cycle of negative thoughts you cannot escape",
            "Comparing yourself unfavourably to others and feeling inadequate"
        };
        var selected = pool.OrderBy(_ => Rnd.Next()).Take(count).ToList();
        var questions = new List<Question>();
        foreach (var text in selected)
            questions.Add(new Question { Id = id++, Text = text });

        return new QuestionCategory
        {
            Name = "Deeper Mood Exploration",
            Icon = "🌧️",
            Description = "Following up on your mood responses to understand patterns more deeply.",
            TimeFrame = "Over the past two weeks, how often have you experienced…",
            Questions = questions
        };
    }

    private static QuestionCategory BuildPhase2Anxiety(ref int id, int count)
    {
        var pool = new List<string>
        {
            "Racing thoughts that make it hard to concentrate or fall asleep",
            "Physical symptoms of anxiety such as rapid heartbeat, sweating, or trembling",
            "Avoiding places, people, or situations because of fear or anxiety",
            "Feeling of dread or panic that comes on suddenly without warning",
            "Over-thinking past conversations or interactions, replaying them in your mind",
            "Fear of being judged or embarrassed in social situations",
            "Difficulty making decisions because you are afraid of making mistakes",
            "Feeling like you are constantly anticipating the worst outcome"
        };
        var selected = pool.OrderBy(_ => Rnd.Next()).Take(count).ToList();
        var questions = new List<Question>();
        foreach (var text in selected)
            questions.Add(new Question { Id = id++, Text = text });

        return new QuestionCategory
        {
            Name = "Anxiety Patterns & Triggers",
            Icon = "🌪️",
            Description = "Understanding specific anxiety triggers and physical responses.",
            TimeFrame = "Over the past two weeks, how often have you…",
            Questions = questions
        };
    }

    private static QuestionCategory BuildPhase2Stress(ref int id, int count)
    {
        var pool = new List<string>
        {
            "Feeling that your workload or responsibilities are unmanageable",
            "Difficulty saying no to additional commitments even when overwhelmed",
            "Physical tension like headaches, tight shoulders, or stomach problems from stress",
            "Procrastinating on important tasks because they feel overwhelming",
            "Feeling resentful about obligations you cannot avoid",
            "Difficulty separating work/study stress from personal time"
        };
        var selected = pool.OrderBy(_ => Rnd.Next()).Take(count).ToList();
        var questions = new List<Question>();
        foreach (var text in selected)
            questions.Add(new Question { Id = id++, Text = text });

        return new QuestionCategory
        {
            Name = "Stress Sources & Impact",
            Icon = "⚡",
            Description = "Identifying specific stressors and how they affect daily life.",
            TimeFrame = "Over the past month, how frequently have you…",
            Questions = questions
        };
    }

    private static QuestionCategory BuildPhase2Sleep(ref int id)
    {
        var questions = new List<Question>
        {
            new() { Id = id++, Text = "Trouble falling asleep because your mind will not stop racing" },
            new() { Id = id++, Text = "Waking up during the night and struggling to fall back asleep" },
            new() { Id = id++, Text = "Feeling physically exhausted even after a full night of sleep" },
            new() { Id = id++, Text = "Changes in appetite — eating significantly more or less than usual" }
        };

        return new QuestionCategory
        {
            Name = "Sleep & Physical Health",
            Icon = "😴",
            Description = "Understanding sleep quality and physical wellness patterns.",
            TimeFrame = "Over the past two weeks, how often have you…",
            Questions = questions
        };
    }

    private static QuestionCategory BuildPhase2Social(ref int id)
    {
        var questions = new List<Question>
        {
            new() { Id = id++, Text = "Withdrawing from friends, family, or social activities" },
            new() { Id = id++, Text = "Feeling lonely or isolated even when around others" },
            new() { Id = id++, Text = "Difficulty opening up to someone about how you are really feeling" },
            new() { Id = id++, Text = "Felt supported and understood by people in your life", ReverseScored = true }
        };

        return new QuestionCategory
        {
            Name = "Social Connection & Support",
            Icon = "🤝",
            Description = "Evaluating social bonds and support systems.",
            TimeFrame = "Over the past two weeks, how often have you…",
            Questions = questions
        };
    }

    private static QuestionCategory BuildPhase2Coping(ref int id)
    {
        var questions = new List<Question>
        {
            new() { Id = id++, Text = "Used healthy coping strategies like exercise, journaling, or talking to someone", ReverseScored = true },
            new() { Id = id++, Text = "Relied on unhealthy habits (excessive screen time, overeating, substance use) to cope" },
            new() { Id = id++, Text = "Taken time for activities that bring you genuine joy or relaxation", ReverseScored = true }
        };

        return new QuestionCategory
        {
            Name = "Coping & Self-Care",
            Icon = "🛡️",
            Description = "Understanding how you are managing and taking care of yourself.",
            TimeFrame = "Over the past two weeks, how often have you…",
            Questions = questions
        };
    }
}
