using Microsoft.AspNetCore.Http;

namespace LittleExplorers.Modules.Content.Endpoints;

internal static class Problems
{
    public static IResult Validation(string field, params string[] messages) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = messages });
}
