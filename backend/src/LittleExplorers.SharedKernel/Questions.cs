namespace LittleExplorers.SharedKernel;

/// <summary>
/// Lets the Learning module ask whether a question is premium-only without referencing Content (ADR-0001, ADR-0007).
/// The Content module implements it. An unknown question id is not premium.
/// </summary>
public interface IQuestionAccessReader
{
    Task<bool> IsPremiumOnlyAsync(Guid questionId, CancellationToken ct = default);
}
