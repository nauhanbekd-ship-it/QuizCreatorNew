using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using QuizCreatorNew.Models;
using QuizCreatorNew.Services;

namespace QuizCreatorNew.Pages;

public class CreateQuizModel : PageModel
{
    private readonly QuizStorageService _storage;

    public CreateQuizModel(QuizStorageService storage)
    {
        _storage = storage;
    }

    [BindProperty]
    public string Title { get; set; } = "";

    [BindProperty]
    public string Question { get; set; } = "";

    [BindProperty]
    public string Answer1 { get; set; } = "";

    [BindProperty]
    public string Answer2 { get; set; } = "";

    [BindProperty]
    public string Answer3 { get; set; } = "";

    [BindProperty]
    public string Answer4 { get; set; } = "";

    [BindProperty]
    public int Correct { get; set; }

    public string Message { get; set; } = "";

    public async Task<IActionResult> OnPostAsync()
    {
        if (string.IsNullOrWhiteSpace(Title) ||
            string.IsNullOrWhiteSpace(Question) ||
            string.IsNullOrWhiteSpace(Answer1) ||
            string.IsNullOrWhiteSpace(Answer2) ||
            string.IsNullOrWhiteSpace(Answer3) ||
            string.IsNullOrWhiteSpace(Answer4) ||
            Correct < 1 || Correct > 4)
        {
            Message = "Барлық өрісті дұрыс толтыр!";
            return Page();
        }

        var quiz = new QuizData
        {
            Title = Title.Trim(),
            Question = Question.Trim(),
            Answers = new List<string>
            {
                Answer1.Trim(),
                Answer2.Trim(),
                Answer3.Trim(),
                Answer4.Trim()
            },
            CorrectAnswer = Correct
        };

        await _storage.AddAsync(quiz);

        return RedirectToPage("/MyQuiz");
    }
}