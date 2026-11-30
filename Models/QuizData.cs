namespace QuizCreatorNew.Models;

public class QuizData
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string Title { get; set; } = "";

    public string Question { get; set; } = "";

    public List<string> Answers { get; set; } = new();

    public int CorrectAnswer { get; set; }
}