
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

    public TournamentQuizModel(
        IWebHostEnvironment env,
        QuizStorageService quizStorage)
    {
        _env = env;
        _quizStorage = quizStorage;
    }

    [BindProperty(SupportsGet = true)]
    public string Code { get; set; } = "";

    [BindProperty]
    public int Answer { get; set; }

    public QuizData? Quiz { get; set; }

    public string Message { get; set; } = "";
    public bool IsFinished { get; set; }

    private string FilePath =>
        Path.Combine(_env.ContentRootPath, "App_Data", "tournaments.json");

    private async Task<TournamentInfo?> FindTournamentAsync()
    {
        if (!System.IO.File.Exists(FilePath))
            return null;

        var json = await System.IO.File.ReadAllTextAsync(FilePath);

        var tournaments =
            JsonSerializer.Deserialize<List<TournamentInfo>>(json)
            ?? new List<TournamentInfo>();

        return tournaments.FirstOrDefault(t =>
            t.Code.Equals(Code, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var tournament = await FindTournamentAsync();

        if (tournament == null)
            return NotFound("Турнир табылмады.");

        if (!tournament.Started)
            return Content("Турнир әлі басталған жоқ.");

        Quiz = (await _quizStorage.GetAllAsync())
            .FirstOrDefault(q => q.Id == tournament.QuizId);

        if (Quiz == null)
            return NotFound("Тест табылмады.");

        return Page();
    }

    public async Task<IActionResult> OnPostSubmitAsync()
    {
        var tournament = await FindTournamentAsync();

        if (tournament == null || !tournament.Started)
            return NotFound("Турнир табылмады немесе әлі басталмаған.");

        Quiz = (await _quizStorage.GetAllAsync())
            .FirstOrDefault(q => q.Id == tournament.QuizId);

        if (Quiz == null)
            return NotFound("Тест табылмады.");

        IsFinished = true;

        if (Answer == Quiz.CorrectAnswer)
            Message = "Дұрыс жауап! Жарайсың!";
        else
            Message = "Қате жауап. Дұрыс жауап нөмірі: " +
                      Quiz.CorrectAnswer;

        return Page();
    }

    public class TournamentInfo
    {
        public string Code { get; set; } = "";
        public string QuizId { get; set; } = "";
        public bool Started { get; set; }
    }
}
