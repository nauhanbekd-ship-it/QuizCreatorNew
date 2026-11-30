using System.Text.Json;
using QuizCreatorNew.Models;

namespace QuizCreatorNew.Services;

public class QuizStorageService
{
    private readonly string _filePath;
    private static readonly SemaphoreSlim Locker = new(1, 1);

    public QuizStorageService(IWebHostEnvironment env)
    {
        var folder = Path.Combine(env.ContentRootPath, "App_Data");

        Directory.CreateDirectory(folder);

        _filePath = Path.Combine(folder, "quizzes.json");
    }

    public async Task<List<QuizData>> GetAllAsync()
    {
        await Locker.WaitAsync();

        try
        {
            if (!File.Exists(_filePath))
                return new List<QuizData>();

            var json = await File.ReadAllTextAsync(_filePath);

            return JsonSerializer.Deserialize<List<QuizData>>(json)
                   ?? new List<QuizData>();
        }
        finally
        {
            Locker.Release();
        }
    }

    public async Task AddAsync(QuizData quiz)
    {
        await Locker.WaitAsync();

        try
        {
            List<QuizData> quizzes = new();

            if (File.Exists(_filePath))
            {
                var json = await File.ReadAllTextAsync(_filePath);

                quizzes = JsonSerializer.Deserialize<List<QuizData>>(json)
                          ?? new List<QuizData>();
            }

            quizzes.Add(quiz);

            var updatedJson = JsonSerializer.Serialize(
                quizzes,
                new JsonSerializerOptions { WriteIndented = true });

            await File.WriteAllTextAsync(_filePath, updatedJson);
        }
        finally
        {
            Locker.Release();
        }
    }
}