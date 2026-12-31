using LittleExplorers.Modules.Content.Data;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>Answers "is this question premium-only?" from the question row (F04 favourites gate, ADR-0007).</summary>
public sealed class QuestionAccessReader(ContentDb db) : IQuestionAccessReader
{
    public Task<bool> IsPremiumOnlyAsync(Guid questionId, CancellationToken ct = default) =>
        db.Questions.AsNoTracking().AnyAsync(q => q.Id == questionId && !q.IsFree, ct);
}
