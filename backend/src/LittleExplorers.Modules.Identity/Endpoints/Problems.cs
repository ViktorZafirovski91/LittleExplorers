using Microsoft.AspNetCore.Http;

namespace LittleExplorers.Modules.Identity.Endpoints;

internal static class Problems
{
    public static IResult Validation(string field, params string[] messages) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = messages });

    public static bool AnyBlank(params string?[] values) => values.Any(string.IsNullOrWhiteSpace);
}
