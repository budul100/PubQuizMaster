using System.Collections.Concurrent;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Records.Event;

namespace PubQuizMaster.Services.Event;

/// <summary>
/// Tracks live scorer stations (presence and workflow position) in memory and
/// notifies listeners about status, answer and round changes.
/// A station can be open in several scorer pages at once (second tab, reloaded page while the
/// old circuit is still retained). Each page reports under its own instance id; the station
/// status is the one of the online instance that changed its position last.
/// </summary>
public sealed class ScorerService
{
    #region Private Fields

    private static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(25);

    // scorerId -> open call of that station to the quizmaster, gone after a restart
    private readonly ConcurrentDictionary<string, HelpRequest> helpRequests = new(StringComparer.OrdinalIgnoreCase);

    // scorerId -> instanceId -> live status of that scorer page
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, ScorerStatus>> statuses =
        new(StringComparer.OrdinalIgnoreCase);

    #endregion Private Fields

    #region Public Events

    /// <summary>Raised when answers were persisted. Listeners should reload their data.</summary>
    public event Action? OnAnswersChanged;

    /// <summary>Raised when a station called or a call ended. Scorer pages re-render their help button.</summary>
    public event Action? OnHelpChanged;

    /// <summary>Raised once when a station starts a call, not for a repeated call of the same station.</summary>
    public event Action<HelpRequest>? OnHelpRequested;

    /// <summary>Raised when a round was started or finalized.</summary>
    public event Action? OnRoundChanged;

    /// <summary>Raised when presence or position of a scorer changed. No data reload required.</summary>
    public event Action? OnStatusChanged;

    #endregion Public Events

    #region Public Methods

    /// <summary>Ends the call of the station: the scorer cancelled it or the quizmaster is on the way.</summary>
    public void ClearHelp(string scorerId)
    {
        if (string.IsNullOrWhiteSpace(scorerId))
        {
            return;
        }

        if (helpRequests.TryRemove(scorerId.Trim(), out _))
        {
            RaiseHelpChanged();
        }
    }

    /// <summary>Removes one scorer page. Other pages of the same station keep their status.</summary>
    public void Disconnect(string scorerId, Guid instanceId)
    {
        if (string.IsNullOrWhiteSpace(scorerId))
        {
            return;
        }

        if (!statuses.TryGetValue(scorerId.Trim(), out var instances))
        {
            return;
        }

        if (instances.TryRemove(instanceId, out _))
        {
            OnStatusChanged?.Invoke();
        }
    }

    /// <summary>Open calls, the oldest first.</summary>
    public HelpRequest[] GetHelpRequests() => [.. helpRequests.Values.OrderBy(r => r.RequestedUtc)];

    /// <summary>
    /// Status of the station: the online page with the latest position change,
    /// or the last seen page if none is online.
    /// </summary>
    public ScorerStatus? GetStatus(string scorerId)
    {
        if (string.IsNullOrWhiteSpace(scorerId))
        {
            return null;
        }

        if (!statuses.TryGetValue(scorerId.Trim(), out var instances))
        {
            return null;
        }

        var all = instances.Values.ToArray();

        return all.Where(IsOnline).MaxBy(s => s.LastChangedUtc)
            ?? all.MaxBy(s => s.LastSeenUtc);
    }

    public bool IsConnected(string scorerId) => IsOnline(GetStatus(scorerId));

    public bool IsHelpRequested(string scorerId)
    {
        return !string.IsNullOrWhiteSpace(scorerId)
            && helpRequests.ContainsKey(scorerId.Trim());
    }

    /// <summary>
    /// True while at least one of the given stations is online and still sorting or scoring
    /// the given round. Reviewing the overview counts as done, so it does not block.
    /// </summary>
    public bool IsScoringActive(Guid roundId, IEnumerable<string> scorerIds)
    {
        return scorerIds.Any(id => IsScoringActive(
            roundId: roundId,
            scorerId: id));
    }

    /// <summary>True while the station is online and still sorting or scoring the given round.</summary>
    public bool IsScoringActive(Guid roundId, string scorerId)
    {
        var status = GetStatus(scorerId);

        return status != null
            && status.RoundId == roundId
            && IsOnline(status)
            && status.Phase is ScoringType.Sorting or ScoringType.Scoring;
    }

    public void NotifyAnswerRecorded() => OnAnswersChanged?.Invoke();

    public void NotifyRoundChanged()
    {
        // A call is only relevant while the round runs
        if (!helpRequests.IsEmpty)
        {
            helpRequests.Clear();
            RaiseHelpChanged();
        }

        OnRoundChanged?.Invoke();
    }

    /// <summary>
    /// Stores the full live position of one scorer page. Also acts as heartbeat:
    /// an unchanged position only refreshes LastSeenUtc.
    /// </summary>
    public void ReportProgress(string scorerId, Guid instanceId, ScoringType phase, Guid? roundId,
        int questionIndex, int teamIndex)
    {
        if (string.IsNullOrWhiteSpace(scorerId))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var instances = statuses.GetOrAdd(scorerId.Trim(), _ => new ConcurrentDictionary<Guid, ScorerStatus>());

        instances.AddOrUpdate(
            instanceId,
            _ => new ScorerStatus(now, now, phase, roundId, questionIndex, teamIndex),
            (_, previous) =>
            {
                var isUnchanged = previous.Phase == phase
                    && previous.RoundId == roundId
                    && previous.QuestionIndex == questionIndex
                    && previous.TeamIndex == teamIndex;

                return new ScorerStatus(
                    LastSeenUtc: now,
                    LastChangedUtc: isUnchanged ? previous.LastChangedUtc : now,
                    Phase: phase,
                    RoundId: roundId,
                    QuestionIndex: questionIndex,
                    TeamIndex: teamIndex);
            });

        OnStatusChanged?.Invoke();
    }

    /// <summary>
    /// The station calls the quizmaster. A station that already calls keeps its first request.
    /// </summary>
    public void RequestHelp(string scorerId, string label)
    {
        if (string.IsNullOrWhiteSpace(scorerId))
        {
            return;
        }

        var id = scorerId.Trim();

        var request = new HelpRequest(
            ScorerId: id,
            Label: string.IsNullOrWhiteSpace(label) ? id : label.Trim(),
            RequestedUtc: DateTime.UtcNow);

        if (helpRequests.TryAdd(id, request))
        {
            OnHelpRequested?.Invoke(request);
            RaiseHelpChanged();
        }
    }

    #endregion Public Methods

    #region Private Methods

    private static bool IsOnline(ScorerStatus? status) => status != null
                                               && DateTime.UtcNow - status.LastSeenUtc < OnlineWindow;

    /// <summary>Dashboards listen to the status event, the scorer pages to the help event.</summary>
    private void RaiseHelpChanged()
    {
        OnHelpChanged?.Invoke();
        OnStatusChanged?.Invoke();
    }

    #endregion Private Methods
}
