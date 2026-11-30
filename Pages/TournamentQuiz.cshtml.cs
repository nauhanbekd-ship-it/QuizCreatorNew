
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Text.Json;
using QuizCreatorNew.Models;
using QuizCreatorNew.Services;

namespace QuizCreatorNew.Pages;

public class TournamentQuizModel : PageModel
{
    private readonly IWebHostEnvironment _env;
    private readonly QuizStorageService _quizStorage;

    private static readonly SemaphoreSlim Locker = new(1, 1);

    private const int QuestionDurationSeconds = 20;

    public TournamentQuizModel(
        IWebHostEnvironment env,
        QuizStorageService quizStorage)
    {
        _env = env;
        _quizStorage = quizStorage;
    }

    [BindProperty(SupportsGet = true)]
    public string Code { get; set; } = "";

    [BindProperty(SupportsGet = true)]
    public string PlayerName { get; set; } = "";

    [BindProperty]
    public int Answer { get; set; }

    public QuizData? Quiz { get; set; }

    public QuizQuestion? CurrentQuestion { get; set; }

    public string Message { get; set; } = "";

    public bool IsFinished { get; set; }

    public bool HasAnswered { get; set; }

    public int CurrentQuestionNumber { get; set; }

    public int TotalQuestions { get; set; }

    public int CurrentXP { get; set; }

    // Таймерге арналған мәліметтер
    public DateTime? QuestionEndsAt { get; set; }

    public double RemainingSeconds { get; set; }

    public bool TimeExpired { get; set; }

    private string FilePath =>
        Path.Combine(
            _env.ContentRootPath,
            "App_Data",
            "tournaments.json");

    private async Task<List<TournamentInfo>> ReadAsync()
    {
        Directory.CreateDirectory(
            Path.GetDirectoryName(FilePath)!);

        if (!System.IO.File.Exists(FilePath))
            return new List<TournamentInfo>();

        string json =
            await System.IO.File.ReadAllTextAsync(FilePath);

        return JsonSerializer.Deserialize<List<TournamentInfo>>(json)
               ?? new List<TournamentInfo>();
    }

    private async Task SaveAsync(List<TournamentInfo> tournaments)
    {
        Directory.CreateDirectory(
            Path.GetDirectoryName(FilePath)!);

        string json = JsonSerializer.Serialize(
            tournaments,
            new JsonSerializerOptions
            {
                WriteIndented = true
            });

        await System.IO.File.WriteAllTextAsync(FilePath, json);
    }

    private async Task<QuizData?> GetQuizAsync(string quizId)
    {
        var quizzes = await _quizStorage.GetAllAsync();

        return quizzes.FirstOrDefault(q => q.Id == quizId);
    }

    private async Task<IActionResult> LoadTournamentPageAsync(
        TournamentInfo tournament)
    {
        tournament.Participants ??= new List<string>();
        tournament.Scores ??= new Dictionary<string, int>();
        tournament.Answers ??= new List<ParticipantAnswer>();

        Quiz = await GetQuizAsync(tournament.QuizId);

        if (Quiz == null)
            return NotFound("Тест табылмады.");

        var questions = GetQuestions(Quiz);

        TotalQuestions = questions.Count;

        if (tournament.Finished)
        {
            IsFinished = true;
            Message = "Турнир аяқталды!";
            return Page();
        }

        if (!tournament.Started)
        {
            Message = "Турнир әлі басталған жоқ.";
            return Page();
        }

        if (!tournament.QuestionOpen)
        {
            Message = "Ұйымдастырушы келесі сұрақты ашуын күт.";
            return Page();
        }

        int index = tournament.CurrentQuestionIndex;

        if (index < 0 || index >= questions.Count)
            return BadRequest("Сұрақ нөмірі дұрыс емес.");

        if (!tournament.Participants.Contains(PlayerName))
        {
            Message = "Алдымен турнирге қатысушы ретінде қосыл.";
            return Page();
        }

        CurrentQuestionNumber = index + 1;
        CurrentQuestion = questions[index];

        HasAnswered = tournament.Answers.Any(a =>
            a.QuestionIndex == index &&
            a.PlayerName.Equals(
                PlayerName,
                StringComparison.OrdinalIgnoreCase));

        CurrentXP = tournament.Scores.TryGetValue(
            PlayerName, out int xp) ? xp : 0;

        // Барлық ойыншыға ортақ аяқталу уақытын есептеу
        if (tournament.QuestionStartedAt.HasValue)
        {
            QuestionEndsAt = tournament.QuestionStartedAt.Value
                .AddSeconds(QuestionDurationSeconds);

            RemainingSeconds = Math.Max(
                0,
                (QuestionEndsAt.Value - DateTime.UtcNow).TotalSeconds);

            TimeExpired = RemainingSeconds <= 0;
        }
        else
        {
            RemainingSeconds = 0;
            TimeExpired = true;
        }

        if (HasAnswered)
        {
            Message = "Жауабың қабылданды. Келесі сұрақты күт.";
        }
        else if (TimeExpired)
        {
            Message = "Уақыт аяқталды! Келесі сұрақты күт.";
        }

        return Page();
    }

    public async Task<IActionResult> OnGetAsync()
    {
        await Locker.WaitAsync();

        try
        {
            var tournaments = await ReadAsync();

            var tournament = tournaments.FirstOrDefault(t =>
                t.Code.Equals(
                    Code,
                    StringComparison.OrdinalIgnoreCase));

            if (tournament == null)
                return NotFound("Турнир табылмады.");

            return await LoadTournamentPageAsync(tournament);
        }
        finally
        {
            Locker.Release();
        }
    }

    public async Task<IActionResult> OnPostSubmitAsync()
    {
        await Locker.WaitAsync();

        try
        {
            var tournaments = await ReadAsync();

            var tournament = tournaments.FirstOrDefault(t =>
                t.Code.Equals(
                    Code,
                    StringComparison.OrdinalIgnoreCase));

            if (tournament == null)
                return NotFound("Турнир табылмады.");

            tournament.Participants ??= new List<string>();
            tournament.Scores ??= new Dictionary<string, int>();
            tournament.Answers ??= new List<ParticipantAnswer>();

            if (!tournament.Started || tournament.Finished)
                return BadRequest("Турнир белсенді емес.");

            if (!tournament.QuestionOpen)
                return BadRequest("Қазір жауап қабылданбайды.");

            if (!tournament.Participants.Contains(PlayerName))
                return Unauthorized();

            // Сервер уақытты тексереді
            if (!tournament.QuestionStartedAt.HasValue)
                return BadRequest("Сұрақ таймері іске қосылмаған.");

            DateTime questionEndsAt = tournament.QuestionStartedAt.Value
                .AddSeconds(QuestionDurationSeconds);

            if (DateTime.UtcNow >= questionEndsAt)
                return BadRequest("Уақыт аяқталды! Жауап қабылданбайды.");

            var quizzes = await _quizStorage.GetAllAsync();

            var quiz = quizzes.FirstOrDefault(q =>
                q.Id == tournament.QuizId);

            if (quiz == null)
                return NotFound("Тест табылмады.");

            var questions = GetQuestions(quiz);

            int index = tournament.CurrentQuestionIndex;

            if (index < 0 || index >= questions.Count)
                return BadRequest("Сұрақ табылмады.");

            bool alreadyAnswered = tournament.Answers.Any(a =>
                a.QuestionIndex == index &&
                a.PlayerName.Equals(
                    PlayerName,
                    StringComparison.OrdinalIgnoreCase));

            if (alreadyAnswered)
                return BadRequest("Сен бұл сұраққа жауап беріп қойдың.");

            var question = questions[index];

            if (Answer < 1 || Answer > question.Answers.Count)
                return BadRequest("Жауап нұсқасын таңда.");

            bool correct = Answer == question.CorrectAnswer;

            int earnedXP = correct ? 1000 : -300;

            if (!tournament.Scores.ContainsKey(PlayerName))
                tournament.Scores[PlayerName] = 0;

            tournament.Scores[PlayerName] += earnedXP;

            tournament.Answers.Add(new ParticipantAnswer
            {
                PlayerName = PlayerName,
                QuestionIndex = index,
                SelectedAnswer = Answer,
                IsCorrect = correct,
                EarnedXP = earnedXP,
                AnsweredAt = DateTime.UtcNow
            });

            await SaveAsync(tournaments);

            return await LoadTournamentPageAsync(tournament);
        }
        finally
        {
            Locker.Release();
        }
    }

    private static List<QuizQuestion> GetQuestions(QuizData quiz)
    {
        if (quiz.Questions != null && quiz.Questions.Count > 0)
            return quiz.Questions;

        return new List<QuizQuestion>
        {
            new QuizQuestion
            {
                Question = quiz.Question,
                Answers = quiz.Answers,
                CorrectAnswer = quiz.CorrectAnswer
            }
        };
    }

    public class TournamentInfo
    {
        public string Id { get; set; } = "";
        public string Code { get; set; } = "";
        public string QuizId { get; set; } = "";

        public bool Started { get; set; }
        public bool Finished { get; set; }
        public bool QuestionOpen { get; set; }

        public int CurrentQuestionIndex { get; set; } = -1;

        public List<string> Participants { get; set; } = new();

        public Dictionary<string, int> Scores { get; set; } = new();

        public List<ParticipantAnswer> Answers { get; set; } = new();

        // Tournaments.cshtml.cs файлымен бірдей уақыт өрісі
        public DateTime? QuestionStartedAt { get; set; }
    }

    public class ParticipantAnswer
    {
        public string PlayerName { get; set; } = "";
        public int QuestionIndex { get; set; }
        public int SelectedAnswer { get; set; }
        public bool IsCorrect { get; set; }
        public int EarnedXP { get; set; }
        public DateTime AnsweredAt { get; set; }
    }
}
