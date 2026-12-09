using Microsoft.AspNetCore.Http;

namespace LittleExplorers.SharedKernel;

/// <summary>Small helpers for consistent API error responses, shared by all modules.</summary>
public static class Problems
{
    public static IResult Validation(string field, params string[] messages) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = messages });

    public static bool AnyBlank(params string?[] values) => values.Any(string.IsNullOrWhiteSpace);
}
