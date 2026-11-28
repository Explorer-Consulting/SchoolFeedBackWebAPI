using FeedBackApp.Backend.Infrastructure.Persistence.Context;
using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;
using FeedBackApp.Core.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FeedBackApp.Backend.Infrastructure.Persistence.Repository
{
    public sealed class SuggestionRepository(AppDBContext db) : ISuggestionRepository
    {
        public async Task<IReadOnlyList<DropDownSuggestion>> UpsertAsync(IEnumerable<DropDownSuggestion> suggestions)
        {
            var toNotify = new List<DropDownSuggestion>();
            var notifiedKeys = new HashSet<(string SurveyId, string QuestionId, string? ParentItemId, string NormalizedKey)>();

            foreach (var s in suggestions)
            {
                if (string.IsNullOrEmpty(s.NormalizedKey))
                    s.NormalizedKey = DropDownAnswerHelper.Normalize(s.RawText);

                s.ParentItemId = string.IsNullOrWhiteSpace(s.ParentItemId) ? null : s.ParentItemId;

                var existing = await db.Set<DropDownSuggestion>().FindAsync(s.Id);
                var newGroupKey = (s.SurveyId, s.QuestionId, s.ParentItemId, s.NormalizedKey);

                if (existing is null)
                {
                    db.Add(s);

                    if (!notifiedKeys.Contains(newGroupKey) && !await GroupExistsAsync(s))
                    {
                        notifiedKeys.Add(newGroupKey);
                        toNotify.Add(s);
                    }
                }
                else if (existing.Status == SuggestionStatus.Pending)
                {
                    var oldParentId = string.IsNullOrWhiteSpace(existing.ParentItemId) ? null : existing.ParentItemId;
                    var oldNormalizedKey = string.IsNullOrEmpty(existing.NormalizedKey)
                        ? DropDownAnswerHelper.Normalize(existing.RawText)
                        : existing.NormalizedKey;

                    var oldGroupKey = (existing.SurveyId, existing.QuestionId, oldParentId, oldNormalizedKey);
                    var contentChanged = existing.RawText != s.RawText
                        || existing.ParentItemId != s.ParentItemId
                        || existing.NormalizedKey != s.NormalizedKey;

                    if (contentChanged)
                    {
                        existing.RawText = s.RawText;
                        existing.ParentItemId = s.ParentItemId;
                        existing.NormalizedKey = s.NormalizedKey;

                        if (oldGroupKey != newGroupKey
                            && !notifiedKeys.Contains(newGroupKey)
                            && !await GroupExistsAsync(existing))
                        {
                            notifiedKeys.Add(newGroupKey);
                            toNotify.Add(existing);
                        }
                    }
                }
            }

            await db.SaveChangesAsync();
            return toNotify;
        }

        public async Task<IReadOnlyList<DropDownSuggestion>> GetBySurveyAsync(
            string surveyId,
            SuggestionStatus? status = null)
        {
            var query = db.Set<DropDownSuggestion>()
                .AsNoTracking()
                .Where(x => x.SurveyId == surveyId);

            if (status.HasValue)
                query = query.Where(x => x.Status == status.Value);

            return await query.ToListAsync();
        }

        private async Task<bool> GroupExistsAsync(DropDownSuggestion candidate)
        {
            var query = db.Set<DropDownSuggestion>()
                .AsNoTracking()
                .Where(x => x.SurveyId == candidate.SurveyId
                         && x.QuestionId == candidate.QuestionId
                         && x.NormalizedKey == candidate.NormalizedKey
                         && x.Id != candidate.Id);

            query = candidate.ParentItemId is null
                ? query.Where(x => x.ParentItemId == null)
                : query.Where(x => x.ParentItemId == candidate.ParentItemId);

            var existingId = await query
                .Select(x => x.Id)
                .FirstOrDefaultAsync();

            return existingId is not null;
        }
    }
}
