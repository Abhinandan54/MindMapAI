using Microsoft.Extensions.Configuration;
using MindMapAI.Models;
using MindMapAI.Services;
using Xunit;

namespace MindMapAI.Tests;

public class AssessmentServiceTests
{
    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private static MindMapAIService CreateAIService()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:ApiKey"] = "YOUR_GEMINI_API_KEY_HERE",
                ["AI:Model"] = "gemini-flash-lite-latest"
            })
            .Build();

        return new MindMapAIService(new StubHttpClientFactory(), config);
    }

    [Fact]
    public void Questionnaire_BaselineHasExpected26Questions()
    {
        var qs = new QuestionnaireService();
        var cats = qs.GetBaselineQuestions();

        Assert.Equal(3, cats.Count);
        Assert.Equal(26, cats.Sum(c => c.Questions.Count));
        Assert.Single(cats.SelectMany(c => c.Questions), q => q.IsSafetyCritical);
    }

    [Theory]
    [InlineData(0, SeverityLevel.Minimal)]
    [InlineData(4, SeverityLevel.Minimal)]
    [InlineData(5, SeverityLevel.Mild)]
    [InlineData(10, SeverityLevel.Moderate)]
    [InlineData(15, SeverityLevel.ModeratelySevere)]
    [InlineData(20, SeverityLevel.Severe)]
    public void Scoring_UsesClinicalCutoffsForPhq9(int score, SeverityLevel expected)
    {
        var actual = AssessmentScoringService.ClassifyCategory("Depression Screening (PHQ-9)", score, score * 100.0 / 27.0);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(4, SeverityLevel.Minimal)]
    [InlineData(7, SeverityLevel.Mild)]
    [InlineData(12, SeverityLevel.Moderate)]
    [InlineData(15, SeverityLevel.Severe)]
    public void Scoring_UsesClinicalCutoffsForGad7(int score, SeverityLevel expected)
    {
        var actual = AssessmentScoringService.ClassifyCategory("Anxiety Screening (GAD-7)", score, score * 100.0 / 21.0);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Scoring_HandlesReverseScoredAndSafetyCriticalFlags()
    {
        var qs = new QuestionnaireService();
        var cats = qs.GetBaselineQuestions();
        var scorer = new AssessmentScoringService();

        var answers = new Dictionary<int, int>();
        foreach (var q in cats.SelectMany(c => c.Questions))
        {
            // Answer 3 ("Nearly every day") to reverse-scored items -> distress score should be 0
            // Answer 1 to safety-critical PHQ-9 item 9 -> should trigger safety flag
            if (q.ReverseScored) answers[q.Id] = 3;
            else if (q.IsSafetyCritical) answers[q.Id] = 1;
            else answers[q.Id] = 0;
        }

        var result = scorer.Score(cats, answers);

        Assert.True(result.SafetyFlagTriggered);
        Assert.Equal(1, result.TotalScore);
    }

    [Fact]
    public void CopingStrategies_PrioritizesElevatedDomainAndSafety()
    {
        var ai = CreateAIService();
        var result = new AssessmentResult
        {
            OverallSeverity = SeverityLevel.Moderate,
            SafetyFlagTriggered = true,
            Categories = new List<CategoryResult>
            {
                new() { CategoryName = "Sleep & Physical Health", Score = 10, MaxScore = 12, Severity = SeverityLevel.Severe },
                new() { CategoryName = "Depression Screening (PHQ-9)", Score = 3, MaxScore = 27, Severity = SeverityLevel.Minimal }
            }
        };

        var strategies = ai.SuggestCopingStrategies(result);

        Assert.NotEmpty(strategies);
        Assert.Equal("Crisis Line", strategies.First().Title);
        Assert.Contains(strategies, s => s.Title == "Sleep Wind-Down Routine");
    }

    [Fact]
    public async Task ChatAsync_InterceptsCrisisLanguageImmediately()
    {
        var ai = CreateAIService();
        string reply = await ai.ChatAsync(new List<ChatMessage>(), "I want to end my life");

        Assert.Contains("9152987821", reply);
        Assert.Contains("9820466627", reply);
    }

    [Fact]
    public void MindMapGenerator_CreatesThreeBranchesFromAssessment()
    {
        var ai = CreateAIService();
        var gen = new MindMapGeneratorService();
        var result = new AssessmentResult
        {
            OverallSeverity = SeverityLevel.Mild,
            TotalScore = 10,
            MaxPossibleScore = 30,
            Categories = new List<CategoryResult>
            {
                new() { CategoryName = "Anxiety Screening (GAD-7)", Score = 7, MaxScore = 21, Severity = SeverityLevel.Mild }
            }
        };

        var tree = gen.GenerateFromAssessment(result, ai.SuggestCopingStrategies(result));

        Assert.Equal("root", tree.Id);
        Assert.Equal(3, tree.Children.Count);
    }

    [Fact]
    public void UserService_SeedsThreeRolesAndHashesPasswords()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "MindMapAI_Tests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var users = UserService.CreateForTesting(tempDir);

            var all = users.GetAll();
            Assert.Contains(all, u => u.Role == AppRoles.Admin);
            Assert.Contains(all, u => u.Role == AppRoles.Counselor);
            Assert.Contains(all, u => u.Role == AppRoles.User);

            var (ok, _, regUser) = users.Register("Test Person", "test@example.com", "Secret123");
            Assert.True(ok);
            Assert.NotNull(regUser);
            Assert.Equal(AppRoles.User, regUser!.Role);
            Assert.NotEqual("Secret123", regUser.PasswordHash);

            var (loginOk, _, loggedIn) = users.ValidateLogin("test@example.com", "Secret123");
            Assert.True(loginOk);
            Assert.Equal(regUser.Id, loggedIn!.Id);

            var (badLogin, _, _) = users.ValidateLogin("test@example.com", "WrongPass");
            Assert.False(badLogin);

            // Counselor sign-up requires Admin approval before login
            var (cOk, _, cPending) = users.Register("Dr. Pending", "pending@example.com", "Secret123", AppRoles.Counselor);
            Assert.True(cOk);
            Assert.Equal(AppRoles.Counselor, cPending!.Role);
            Assert.False(cPending.IsActive);
            Assert.False(users.ValidateLogin("pending@example.com", "Secret123").Success);

            Assert.True(users.ToggleActive(cPending.Id));
            Assert.True(users.ValidateLogin("pending@example.com", "Secret123").Success);

            // Public registration cannot self-assign Admin
            var (escOk, _, escUser) = users.Register("Sneaky", "sneaky@example.com", "Secret123", AppRoles.Admin);
            Assert.True(escOk);
            Assert.Equal(AppRoles.User, escUser!.Role);

            // Admin can create an active Counselor directly
            var (adminCreated, _, directCounselor) = users.CreateCounselorByAdmin("Dr. Direct", "direct@example.com", "Secret123");
            Assert.True(adminCreated);
            Assert.Equal(AppRoles.Counselor, directCounselor!.Role);
            Assert.True(directCounselor.IsActive);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void HistoryService_IsolatesSessionsPerUser()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "MindMapAI_Hist_" + Guid.NewGuid().ToString("N"));
        try
        {
            var hist = HistoryService.CreateForTesting(tempDir);
            var userA = Guid.NewGuid();
            var userB = Guid.NewGuid();

            hist.Save(new HistorySession { UserId = userA, TotalScore = 5, MaxPossibleScore = 30 });
            hist.Save(new HistorySession { UserId = userB, TotalScore = 20, MaxPossibleScore = 30 });

            Assert.Single(hist.LoadForUser(userA));
            Assert.Single(hist.LoadForUser(userB));
            Assert.Equal(2, hist.Load().Count);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void ReferralService_CreatesAndRespondsToConsentedReferral()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "MindMapAI_Ref_" + Guid.NewGuid().ToString("N"));
        try
        {
            var refs = ReferralService.CreateForTesting(tempDir);
            var userId = Guid.NewGuid();
            var referral = new CounselorReferral
            {
                UserId = userId,
                UserDisplayName = "Alex",
                UserEmail = "alex@example.com",
                SessionId = Guid.NewGuid(),
                OverallSeverity = SeverityLevel.Moderate,
                OverallPercentage = 52.0,
                UserNote = "Need study stress advice"
            };

            refs.Create(referral);
            Assert.Single(refs.GetByUser(userId));

            bool updated = refs.Respond(referral.Id, "Dr. Meera", "Let's schedule a check-in.", "Responded");
            Assert.True(updated);
            Assert.Equal("Responded", refs.GetByUser(userId).Single().Status);
            Assert.Equal("Let's schedule a check-in.", refs.GetByUser(userId).Single().CounselorNote);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData("hi", "hi")]
    [InlineData("PA", "pa")]
    [InlineData("te", "te")]
    [InlineData("mr", "mr")]
    [InlineData("ml", "ml")]
    [InlineData("unknown", "en")]
    [InlineData(null, "en")]
    public void TranslationService_NormalizesSupportedLanguages(string? input, string expected)
    {
        Assert.Equal(expected, TranslationService.NormalizeLang(input));
    }

    [Fact]
    public void MindMapGenerator_LocalizesNodesForHindiAndPunjabi()
    {
        var ai = CreateAIService();
        var gen = new MindMapGeneratorService();
        var result = new AssessmentResult
        {
            OverallSeverity = SeverityLevel.Moderate,
            TotalScore = 15,
            MaxPossibleScore = 30
        };

        var hiTree = gen.GenerateFromAssessment(result, ai.SuggestCopingStrategies(result), "hi");
        var paTree = gen.GenerateFromAssessment(result, ai.SuggestCopingStrategies(result), "pa");

        Assert.Equal("मेरी मानसिक स्वास्थ्य स्थिति", hiTree.Title);
        Assert.Equal("ਮੇਰੀ ਮਾਨਸਿਕ ਸਿਹਤ ਸਥਿਤੀ", paTree.Title);
    }
}
