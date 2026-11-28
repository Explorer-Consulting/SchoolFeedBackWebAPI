using FeedBackApp.Backend.Infrastructure.Persistence.Context;
using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;
using FeedBackApp.Core.Repositories;
using System;
using System.Collections.Generic;
using System.Text;

namespace FeedBackApp.Backend.Infrastructure.Persistence.Repository
{
    public sealed class SuggestionRepository(AppDBContext db) : ISuggestionRepository
    {
        public async Task<IReadOnlyList<DropDownSuggestion>> UpsertAsync(IEnumerable<DropDownSuggestion> suggestions)
        {
            var changed = new List<DropDownSuggestion>();

            foreach (var s in suggestions)
            {
                var existing = await db.Set<DropDownSuggestion>().FindAsync(s.Id);

                if (existing is null)
                {
                    db.Add(s);
                    changed.Add(s);
                }
                else if (existing.Status == SuggestionStatus.Pending && existing.RawText != s.RawText)
                {
                    existing.RawText = s.RawText;
                    existing.ParentItemId = s.ParentItemId;
                    changed.Add(existing);
                }
            }

            await db.SaveChangesAsync();
            return changed;
        }
    }
}
