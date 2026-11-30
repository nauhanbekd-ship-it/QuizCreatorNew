
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Text.Json;
using QuizCreatorNew.Models;
using QuizCreatorNew.Services;

namespace QuizCreatorNew.Pages;

public class TournamentsModel : PageModel
{
    private readonly IWebHostEnvironment _env;
    private readonly QuizStorageService _quizStorage;

    private static readonly SemaphoreSlim Locker = new(1, 1);

    // Әр сұраққа берілетін уақыт
    private const int QuestionDurationSeconds = 20;

    public TournamentsModel(
        IWebHostEnvironment env,
        QuizStorageService quizStorage)
    {
        _env = env;
        _quizStorage = quizStorage;
    }

    [BindProperty]
    public string CreateTitle { get; set; } = "";

    [BindProperty]
    public string CreatorName { get; set; } = "";

    [BindProperty]
    public int MaxParticipants { get; set; } = 10;

    [BindProperty]
    public string SelectedQuizId { get; set; } = "";

    [BindProperty]
    public string JoinCode { get; set; } = "";

    [BindProperty]
    public string PlayerName { get; set; } = "";

    public List<Tournament> Tournaments { get; set; } = new();

    public List<QuizData> Quizzes { get; set; } = new();

    public string Message { get; set; } = "";

    public bool IsError { get; set; }

    public string WatchCode { get; set; } = "";

    public string WatchHostKey { get; set; } = "";

    private string FilePath =>
        Path.Combine(_env.ContentRootPath, "App_Data", "tournaments.json");

    private async Task<List<Tournament>> ReadAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

        if (!System.IO.File.Exists(FilePath))
            return new List<Tournament>();

        string json = await System.IO.File.ReadAllTextAsync(FilePath);

        return JsonSerializer.Deserialize<List<Tournament>>(json)
               ?? new List<Tournament>();
    }

    private async Task SaveAsync(List<Tournament> data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

        string json = JsonSerializer.Serialize(
            data,
            new JsonSerializerOptions { WriteIndented = true });

        await System.IO.File.WriteAllTextAsync(FilePath, json);
    }

    private static bool IsHost(Tournament tournament, string hostKey)
    {
        return !string.IsNullOrWhiteSpace(hostKey) &&
               !string.IsNullOrWhiteSpace(tournament.HostKey) &&
               tournament.HostKey == hostKey;
    }

    private static void PrepareTournament(Tournament tournament)
    {
        tournament.Participants ??= new List<string>();
        tournament.Scores ??= new Dictionary<string, int>();
        tournament.Answers ??= new List<ParticipantAnswer>();
    }

    private static int GetQuestionCount(QuizData quiz)
    {
        return quiz.Questions != null && quiz.Questions.Count > 0
            ? quiz.Questions.Count
            : 1;
    }

    public async Task OnGetAsync(string? watch, string? hostKey)
    {
        WatchCode = watch ?? "";
        WatchHostKey = hostKey ?? "";

        Quizzes = await _quizStorage.GetAllAsync();

        await LoadTournamentsAsync();
    }

    private async Task LoadTournamentsAsync()
    {
        await Locker.WaitAsync();

        try
        {
            Tournaments = await ReadAsync();

            foreach (var tournament in Tournaments)
                PrepareTournament(tournament);
        }
        finally
        {
            Locker.Release();
        }
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        Quizzes = await _quizStorage.GetAllAsync();

        var selectedQuiz = Quizzes.FirstOrDefault(
            q => q.Id == SelectedQuizId);

        if (string.IsNullOrWhiteSpace(CreateTitle) ||
            string.IsNullOrWhiteSpace(CreatorName) ||
            selectedQuiz == null)
        {
            Message = "Турнир атауын, ойыншы атын және тестті таңда!";
            IsError = true;

            await LoadTournamentsAsync();
            return Page();
        }

        if (MaxParticipants < 2 || MaxParticipants > 50)
        {
            Message = "Қатысушылар саны 2 мен 50 арасында болуы керек!";
            IsError = true;

            await LoadTournamentsAsync();
            return Page();
        }

        await Locker.WaitAsync();

        try
        {
            var data = await ReadAsync();

            string code;

            do
            {
                code = "QZ-" + Random.Shared.Next(100000, 999999);
            }
            while (data.Any(t => t.Code == code));

            string hostKey = Guid.NewGuid().ToString("N");
            string creator = CreatorName.Trim();

            var tournament = new Tournament
            {
                Id = Guid.NewGuid().ToString(),
                Title = CreateTitle.Trim(),
                Code = code,
                HostKey = hostKey,
                CreatorName = creator,
                MaxParticipants = MaxParticipants,
                QuizId = selectedQuiz.Id,
                CreatedAt = DateTime.Now,

                Participants = new List<string> { creator },

                Scores = new Dictionary<string, int>
                {
                    [creator] = 0
                },

                Answers = new List<ParticipantAnswer>(),

                Started = false,
                Finished = false,
                QuestionOpen = false,
                CurrentQuestionIndex = -1,
                QuestionStartedAt = null
            };

            data.Add(tournament);

            await SaveAsync(data);

            WatchCode = code;
            WatchHostKey = hostKey;

            Message = $"Турнир құрылды! Шақыру коды: {code}";
            IsError = false;
        }
        finally
        {
            Locker.Release();
        }

        await LoadTournamentsAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostJoinAsync()
    {
        Quizzes = await _quizStorage.GetAllAsync();

        if (string.IsNullOrWhiteSpace(JoinCode) ||
            string.IsNullOrWhiteSpace(PlayerName))
        {
            Message = "Турнир кодын және ойыншы атын енгіз!";
            IsError = true;

            await LoadTournamentsAsync();
            return Page();
        }

        await Locker.WaitAsync();

        try
        {
            var data = await ReadAsync();

            var tournament = data.FirstOrDefault(t =>
                t.Code.Equals(
                    JoinCode.Trim(),
                    StringComparison.OrdinalIgnoreCase));

            if (tournament == null)
            {
                Message = "Турнир табылмады!";
                IsError = true;
            }
            else
            {
                PrepareTournament(tournament);

                if (tournament.Started || tournament.Finished)
                {
                    Message = "Бұл турнирге қосылу жабық!";
                    IsError = true;
                }
                else if (tournament.Participants.Any(p =>
                    p.Equals(PlayerName.Trim(),
                        StringComparison.OrdinalIgnoreCase)))
                {
                    Message = "Бұл ойыншы аты тіркелген!";
                    IsError = true;
                }
                else if (tournament.Participants.Count >=
                         tournament.MaxParticipants)
                {
                    Message = "Турнирде бос орын жоқ!";
                    IsError = true;
                }
                else
                {
                    string name = PlayerName.Trim();

                    tournament.Participants.Add(name);
                    tournament.Scores[name] = 0;

                    await SaveAsync(data);

                    WatchCode = tournament.Code;

                    Message =
                        "Турнирге сәтті қосылдың! Ұйымдастырушының бастауын күт.";

                    IsError = false;
                }
            }
        }
        finally
        {
            Locker.Release();
        }

        await LoadTournamentsAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostStartAsync(
        string code,
        string hostKey)
    {
        await Locker.WaitAsync();

        try
        {
            var data = await ReadAsync();

            var tournament = data.FirstOrDefault(t =>
                t.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

            if (tournament == null)
                return NotFound("Турнир табылмады.");

            PrepareTournament(tournament);

            if (!IsHost(tournament, hostKey))
                return Unauthorized();

            if (tournament.Started || tournament.Finished)
                return BadRequest("Турнир бұрын басталған немесе аяқталған.");

            if (tournament.Participants.Count < 2)
                return BadRequest("Кемінде 2 қатысушы қажет.");

            var quizzes = await _quizStorage.GetAllAsync();

            var quiz = quizzes.FirstOrDefault(q => q.Id == tournament.QuizId);

            if (quiz == null)
                return NotFound("Тест табылмады.");

            if (GetQuestionCount(quiz) < 1)
                return BadRequest("Тестте сұрақ жоқ.");

            tournament.Answers.Clear();
            tournament.Started = true;
            tournament.Finished = false;
            tournament.CurrentQuestionIndex = 0;
            tournament.QuestionOpen = true;

            // Таймерді бастау
            tournament.QuestionStartedAt = DateTime.UtcNow;

            await SaveAsync(data);

            return new JsonResult(new
            {
                success = true,
                message = "Турнир басталды!",
                durationSeconds = QuestionDurationSeconds,
                questionEndsAt = tournament.QuestionStartedAt.Value
                    .AddSeconds(QuestionDurationSeconds)
            });
        }
        finally
        {
            Locker.Release();
        }
    }

    public async Task<IActionResult> OnPostNextAsync(
        string code,
        string hostKey)
    {
        await Locker.WaitAsync();

        try
        {
            var data = await ReadAsync();

            var tournament = data.FirstOrDefault(t =>
                t.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

            if (tournament == null)
                return NotFound("Турнир табылмады.");

            PrepareTournament(tournament);

            if (!IsHost(tournament, hostKey))
                return Unauthorized();

            if (!tournament.Started || tournament.Finished)
                return BadRequest("Турнир белсенді емес.");

            var quizzes = await _quizStorage.GetAllAsync();

            var quiz = quizzes.FirstOrDefault(q => q.Id == tournament.QuizId);

            if (quiz == null)
                return NotFound("Тест табылмады.");

            int questionCount = GetQuestionCount(quiz);

            if (tournament.CurrentQuestionIndex >= questionCount - 1)
            {
                return BadRequest(
                    "Бұл соңғы сұрақ. Турнирді аяқтауға болады.");
            }

            tournament.CurrentQuestionIndex++;
            tournament.QuestionOpen = true;

            // Жаңа сұраққа жаңа 20 секунд
            tournament.QuestionStartedAt = DateTime.UtcNow;

            await SaveAsync(data);

            return new JsonResult(new
            {
                success = true,
                currentQuestionIndex = tournament.CurrentQuestionIndex,
                questionNumber = tournament.CurrentQuestionIndex + 1,
                totalQuestions = questionCount,
                durationSeconds = QuestionDurationSeconds,
                questionEndsAt = tournament.QuestionStartedAt.Value
                    .AddSeconds(QuestionDurationSeconds)
            });
        }
        finally
        {
            Locker.Release();
        }
    }

    public async Task<IActionResult> OnPostFinishAsync(
        string code,
        string hostKey)
    {
        await Locker.WaitAsync();

        try
        {
            var data = await ReadAsync();

            var tournament = data.FirstOrDefault(t =>
                t.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

            if (tournament == null)
                return NotFound("Турнир табылмады.");

            PrepareTournament(tournament);

            if (!IsHost(tournament, hostKey))
                return Unauthorized();

            if (!tournament.Started || tournament.Finished)
                return BadRequest("Турнирді аяқтау мүмкін емес.");

            tournament.Finished = true;
            tournament.QuestionOpen = false;

            await SaveAsync(data);

            var ranking = tournament.Scores
                .OrderByDescending(x => x.Value)
                .Select((x, index) => new
                {
                    place = index + 1,
                    player = x.Key,
                    xp = x.Value
                })
                .ToList();

            return new JsonResult(new
            {
                success = true,
                message = "Турнир аяқталды!",
                ranking
            });
        }
        finally
        {
            Locker.Release();
        }
    }

    public async Task<IActionResult> OnGetStatusAsync(string code)
    {
        await Locker.WaitAsync();

        try
        {
            var data = await ReadAsync();

            var tournament = data.FirstOrDefault(t =>
                t.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

            if (tournament == null)
                return new JsonResult(new { found = false });

            PrepareTournament(tournament);

            var quizzes = await _quizStorage.GetAllAsync();

            var quiz = quizzes.FirstOrDefault(q => q.Id == tournament.QuizId);

            int questionCount = quiz == null ? 0 : GetQuestionCount(quiz);

            int answeredCount = tournament.Answers
                .Where(a => a.QuestionIndex == tournament.CurrentQuestionIndex)
                .Select(a => a.PlayerName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            var ranking = tournament.Scores
                .OrderByDescending(x => x.Value)
                .Select((x, index) => new
                {
                    place = index + 1,
                    player = x.Key,
                    xp = x.Value
                })
                .ToList();

            DateTime? questionEndsAt = null;
            double remainingSeconds = 0;

            if (tournament.QuestionOpen &&
                tournament.QuestionStartedAt.HasValue)
            {
                questionEndsAt = tournament.QuestionStartedAt.Value
                    .AddSeconds(QuestionDurationSeconds);

                remainingSeconds = Math.Max(
                    0,
                    (questionEndsAt.Value - DateTime.UtcNow).TotalSeconds);
            }

            return new JsonResult(new
            {
                found = true,
                started = tournament.Started,
                finished = tournament.Finished,
                questionOpen = tournament.QuestionOpen,
                currentQuestionIndex = tournament.CurrentQuestionIndex,
                questionNumber = tournament.CurrentQuestionIndex + 1,
                totalQuestions = questionCount,
                participants = tournament.Participants,
                participantCount = tournament.Participants.Count,
                answeredCount,
                scores = tournament.Scores,
                ranking,

                // Таймер ақпараты
                durationSeconds = QuestionDurationSeconds,
                questionStartedAt = tournament.QuestionStartedAt,
                questionEndsAt,
                remainingSeconds
            });
        }
        finally
        {
            Locker.Release();
        }
    }

    public class Tournament
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Code { get; set; } = "";
        public string HostKey { get; set; } = "";
        public string CreatorName { get; set; } = "";
        public int MaxParticipants { get; set; }
        public string QuizId { get; set; } = "";
        public DateTime CreatedAt { get; set; }

        public List<string> Participants { get; set; } = new();

        public Dictionary<string, int> Scores { get; set; } = new();

        public List<ParticipantAnswer> Answers { get; set; } = new();

        public bool Started { get; set; }
        public bool Finished { get; set; }
        public bool QuestionOpen { get; set; }
        public int CurrentQuestionIndex { get; set; } = -1;

        // Сұрақтың сервердегі басталу уақыты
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
