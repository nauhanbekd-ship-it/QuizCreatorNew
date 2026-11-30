
namespace QuizCreatorNew.Models;

public class QuizData
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string Title { get; set; } = "";

    // Жаңа көп сұрақты жүйе
    public List<QuizQuestion> Questions { get; set; } = new();

    // Бұрынғы тесттермен үйлесімділік үшін
    public string Question { get; set; } = "";

    public List<string> Answers { get; set; } = new();

    public int CorrectAnswer { get; set; }
}

public class QuizQuestion
{
    public string Question { get; set; } = "";

    public List<string> Answers { get; set; } = new();

    public int CorrectAnswer { get; set; }
}
