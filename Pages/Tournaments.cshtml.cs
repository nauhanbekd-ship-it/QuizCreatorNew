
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

    private string FilePath =>
        Path.Combine(_env.ContentRootPath, "App_Data", "tournaments.json");

    private async Task<List<Tournament>> ReadAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

        if (!System.IO.File.Exists(FilePath))
            return new();

        string json = await System.IO.File.ReadAllTextAsync(FilePath);

        return JsonSerializer.Deserialize<List<Tournament>>(json) ?? new();
    }

    private async Task SaveAsync(List<Tournament> data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

        string json = JsonSerializer.Serialize(data,
            new JsonSerializerOptions { WriteIndented = true });

        await System.IO.File.WriteAllTextAsync(FilePath, json);
    }

    public async Task OnGetAsync(string? watch)
    {
        WatchCode = watch ?? "";
        Quizzes = await _quizStorage.GetAllAsync();
        await LoadTournamentsAsync();
    }

    private async Task LoadTournamentsAsync()
    {
        await Locker.WaitAsync();
        try
        {
            Tournaments = await ReadAsync();
        }
        finally
        {
            Locker.Release();
        }
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        Quizzes = await _quizStorage.GetAllAsync();

        var selectedQuiz = Quizzes.FirstOrDefault(q => q.Id == SelectedQuizId);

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
            Message = "Қатысушылар саны 2 мен 50 аралығында болуы керек!";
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

            var tournament = new Tournament
            {
                Id = Guid.NewGuid().ToString(),
                Title = CreateTitle.Trim(),
                Code = code,
                CreatorName = CreatorName.Trim(),
                MaxParticipants = MaxParticipants,
                QuizId = selectedQuiz.Id,
                CreatedAt = DateTime.Now,
                Participants = new List<string> { CreatorName.Trim() },
                Started = false
            };

            data.Add(tournament);
            await SaveAsync(data);

            WatchCode = code;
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
                t.Code.Equals(JoinCode.Trim(),
                    StringComparison.OrdinalIgnoreCase));

            if (tournament == null)
            {
                Message = "Мұндай кодпен турнир табылмады!";
                IsError = true;
            }
            else if (tournament.Started)
            {
                Message = "Бұл турнир басталып кетті!";
                IsError = true;
            }
            else if (tournament.Participants.Any(p =>
                p.Equals(PlayerName.Trim(),
                    StringComparison.OrdinalIgnoreCase)))
            {
                Message = "Сен бұл турнирге тіркеліп қойғансың!";
                IsError = true;
            }
            else if (tournament.Participants.Count >= tournament.MaxParticipants)
            {
                Message = "Бұл турнирде бос орын жоқ!";
                IsError = true;
            }
            else
            {
                tournament.Participants.Add(PlayerName.Trim());

                if (tournament.Participants.Count >= 2)
                    tournament.Started = true;

                await SaveAsync(data);

                WatchCode = tournament.Code;
                Message = tournament.Started
                    ? "Екі қатысушы жиналды! Тест басталады."
                    : $"«{tournament.Title}» турниріне сәтті қосылдың!";

                IsError = false;
            }
        }
        finally
        {
            Locker.Release();
        }

        Quizzes = await _quizStorage.GetAllAsync();
        await LoadTournamentsAsync();
        return Page();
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

            return new JsonResult(new
            {
                found = true,
                started = tournament.Started,
                quizId = tournament.QuizId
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
        public string CreatorName { get; set; } = "";
        public int MaxParticipants { get; set; }
        public string QuizId { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public List<string> Participants { get; set; } = new();
        public bool Started { get; set; }
    }
}
