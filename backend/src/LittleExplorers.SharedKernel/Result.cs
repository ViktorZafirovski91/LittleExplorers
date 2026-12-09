namespace LittleExplorers.SharedKernel;

/// <summary>Minimal result type for operations that can fail without throwing.</summary>
public readonly record struct Result(bool Succeeded, string? Error)
{
    public static Result Ok() => new(true, null);
    public static Result Fail(string error) => new(false, error);
}
