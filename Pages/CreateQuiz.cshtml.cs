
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
    public List<QuizQuestion> Questions { get; set; } = new()
    {
        new QuizQuestion()
    };

    public string Message { get; set; } = "";

    public async Task<IActionResult> OnPostAsync()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            Message = "Тест атауын енгіз!";
            return Page();
        }

        if (Questions == null || Questions.Count == 0 ||
            Questions.Count > 50)
        {
            Message = "1 мен 50 аралығында сұрақ қос!";
            return Page();
        }

        foreach (var question in Questions)
        {
            if (string.IsNullOrWhiteSpace(question.Question) ||
                question.Answers == null ||
                question.Answers.Count != 4 ||
                question.Answers.Any(string.IsNullOrWhiteSpace) ||
                question.CorrectAnswer < 1 ||
                question.CorrectAnswer > 4)
            {
                Message = "Әр сұраққа 4 жауап нұсқасын және дұрыс жауапты толтыр!";
                return Page();
            }
        }

        var quiz = new QuizData
        {
            Title = Title.Trim(),
            Questions = Questions.Select(q => new QuizQuestion
            {
                Question = q.Question.Trim(),
                Answers = q.Answers.Select(a => a.Trim()).ToList(),
                CorrectAnswer = q.CorrectAnswer
            }).ToList()
        };

        // Ескі жүйемен үйлесімділік
        var firstQuestion = quiz.Questions[0];

        quiz.Question = firstQuestion.Question;
        quiz.Answers = firstQuestion.Answers;
        quiz.CorrectAnswer = firstQuestion.CorrectAnswer;

        await _storage.AddAsync(quiz);

        return RedirectToPage("/MyQuiz");
    }
}
