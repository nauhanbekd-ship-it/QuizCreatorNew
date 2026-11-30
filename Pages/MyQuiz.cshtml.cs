using Microsoft.AspNetCore.Mvc.RazorPages;
using QuizCreatorNew.Models;
using QuizCreatorNew.Services;

namespace QuizCreatorNew.Pages;

public class MyQuizModel : PageModel
{
    private readonly QuizStorageService _storage;

    public MyQuizModel(QuizStorageService storage)
    {
        _storage = storage;
    }

    public List<QuizData> Quizzes { get; set; } = new();

    public async Task OnGetAsync()
    {
        Quizzes = await _storage.GetAllAsync();
    }
}