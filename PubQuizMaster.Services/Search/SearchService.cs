using Microsoft.EntityFrameworkCore;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Extensions;
using PubQuizMaster.Core.Models.Standings;
using PubQuizMaster.Core.Records.Search;
using PubQuizMaster.Data;
using PubQuizMaster.Services.Common;
using PubQuizMaster.Services.Standings;

namespace PubQuizMaster.Services.Search;

/// <summary>Global search over quiz nights (title, description) and teams (name).</summary>
public sealed class SearchService(IDbContextFactory<AppDbContext> dbFactory)
{
    #region Public Methods

    public async Task<SearchResult> SearchAsync(string text, int quizLimit, int teamLimit,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var pattern = LikePattern.Contains(text);

        var quizQuery = db.Quizzes
            .AsNoTracking()
            .Where(q => EF.Functions.ILike(q.Title, pattern)
                || (q.Description != null && EF.Functions.ILike(q.Description, pattern)));

        var teamQuery = GetTeams(
            db: db,
            text: text,
            pattern: pattern);

        var quizzes = await quizQuery
            .OrderByDescending(q => q.Date)
            .ThenByDescending(q => q.Id)
            .Take(quizLimit)
            .Select(q => new QuizHit(
                q.Id,
                q.Title,
                q.Date,
                q.Description,
                q.Status,
                q.IsLegacyImport,
                q.IsLegacyImport
                    ? q.Results.Count
                    : q.ParticipatingTeams.Count))
            .ToArrayAsync(ct);

        var teams = await teamQuery
            .OrderBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Take(teamLimit)
            .Select(t => new TeamHit(
                t.Id,
                t.Name,
                t.IsNonCompetitive,
                t.Results.Count(r => r.Quiz.Status == QuizStatus.Completed),
                t.Results
                    .Where(r => r.Quiz.Status == QuizStatus.Completed)
                    .Max(r => (DateOnly?)r.Quiz.Date)))
            .ToArrayAsync(ct);

        return new SearchResult(
            Quizzes: quizzes,
            QuizCount: await quizQuery.CountAsync(ct),
            // Same collation as the other team lists, the database sorts umlauts differently
            Teams: [.. teams.OrderBy(t => t.Name, TeamNameComparer.Instance)],
            TeamCount: await teamQuery.CountAsync(ct));
    }

    #endregion Public Methods

    #region Private Methods

    /// <summary>The normalized name is searched as well, so punctuation in a name does not matter.</summary>
    private static IQueryable<Team> GetTeams(AppDbContext db, string text, string pattern)
    {
        var teams = db.Teams.AsNoTracking();
        var normalized = MatchingService.Normalize(text);

        if (normalized.Length == 0)
        {
            return teams.Where(t => EF.Functions.ILike(t.Name, pattern));
        }

        var normalizedPattern = LikePattern.Contains(normalized);

        return teams.Where(t => EF.Functions.ILike(t.Name, pattern)
            || EF.Functions.ILike(t.Normalized, normalizedPattern));
    }

    #endregion Private Methods
}
