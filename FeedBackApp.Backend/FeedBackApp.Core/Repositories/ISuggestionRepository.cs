using FeedBackApp.Core.Model;
using System;
using System.Collections.Generic;
using System.Text;

namespace FeedBackApp.Core.Repositories
{
    public interface ISuggestionRepository
    {
        Task<IReadOnlyList<DropDownSuggestion>> UpsertAsync(IEnumerable<DropDownSuggestion> suggestions);
    }
}
