using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Models.Content;
using PubQuizMaster.Core.Models.Standings;
using PubQuizMaster.Core.Records.Event;
using PubQuizMaster.Services.Common;
using PubQuizMaster.Services.Event;
using PubQuizMaster.Web.Enums;
using PubQuizMaster.Web.Helpers;

namespace PubQuizMaster.Web.Pages.Event;

public sealed partial class Scorer
    : ComponentBase, IDisposable
{
    #region Private Fields

    // Taps right after the last answer of a sheet must not skip the notice of the next sheet unseen
    private static readonly TimeSpan sheetBreakDelay = TimeSpan.FromMilliseconds(600);

    private readonly CancellationTokenSource heartbeatCts = new();

    // Identifies this page among other open pages of the same scorer station
    private readonly Guid instanceId = Guid.NewGuid();
    private readonly Dictionary<(Guid TeamId, int QuestionIndex), bool?> recordedAnswers = [];

    private List<Team> assignedTeams = [];
    private Core.Models.Event.Scorer? assignment;
    private ElementReference containerRef;
    private ScoringPhase currentPhase = ScoringPhase.Connect;
    private int currentQuestionIndex;
    private string currentScorerId = string.Empty;
    private int currentTeamIndex;
    private string? errorMessage;
    private PeriodicTimer? heartbeatTimer;
    private string inputScorerId = string.Empty;
    private bool isLoading;

    // Practice mode: sample round in this page only, nothing is recorded
    private bool isPractice;

    private bool isPracticeHintShown;
    private bool isRegistered;

    // By team: the next sheet is announced before its first question
    private bool isSheetBreak;

    // Language of the page, first the one of the device (see LoadLanguageAsync)
    private string language = ScorerLanguages.Codes[0];

    // Order of the scoring, each scorer chooses it and may switch at any time
    private ScoringMode mode = ScoringMode.ByQuestion;
    private string? newTeamsHint;

    // Station, quiz night and preliminary teams while no round assigns this station
    private StationPreview? preview;

    private int questionCount = 20;
    private Core.Models.Event.Round? round;

    // Imported questions of the open round, null if the round is not linked to any
    private Core.Models.Content.Round? roundContent;

    private DateTime sheetBreakStarted;

    private ScorerTexts texts = new(ScorerLanguages.Codes[0]);

    #endregion Private Fields

    #region Public Properties

    [SupplyParameterFromQuery(Name = "scorerId")]
    public string? ScorerIdQuery { get; set; }

    [Parameter]
    public string? ScorerIdRoute { get; set; }

    #endregion Public Properties

    #region Private Properties

    private int CompletionPercentage
    {
        get
        {
            var totalCells = assignedTeams.Count * questionCount;
            if (totalCells == 0)
            {
                return 0;
            }

            var answered = recordedAnswers.Values.Count(v => v.HasValue);
            return (int)Math.Round((double)answered / totalCells * 100);
        }
    }

    private Question? CurrentQuestion => roundContent?.GetQuestion(currentQuestionIndex);

    private Team? CurrentTeam => assignedTeams.Count > currentTeamIndex
        ? assignedTeams[currentTeamIndex]
        : null;

    private ScoringGrid Grid => new(
        Mode: mode,
        TeamCount: assignedTeams.Count,
        QuestionCount: questionCount);

    private bool IsHelpRequested => isRegistered
        && SessionService.IsHelpRequested(currentScorerId);

    [Inject] private IJSRuntime Js { get; set; } = null!;

    [Inject] private QuizService LiveQuizService { get; set; } = null!;

    /// <summary>Open cells to work off, counted over all sheets.</summary>
    private int OpenCount
    {
        get
        {
            var grid = Grid;
            var result = 0;

            for (var position = 0; position < grid.Count; position++)
            {
                var (teamIndex, questionIndex) = grid.GetCell(position);

                if (IsOpen(teamIndex, questionIndex))
                {
                    result++;
                }
            }

            return result;
        }
    }

    /// <summary>Position of the current cell in the order of the scoring mode.</summary>
    private int Position => Grid.GetPosition(
        teamIndex: currentTeamIndex,
        questionIndex: currentQuestionIndex);

    /// <summary>
    /// The cell before the current one in scoring order: with the mode by question the previous sheet
    /// of the same question (or the last sheet of the previous question), by team the previous question
    /// of the same sheet (or the last question of the previous sheet). Null on the very first cell.
    /// </summary>
    private (Team Team, int QuestionIndex, bool? Answer)? PreviousCell
    {
        get
        {
            if (CurrentTeam is null
                || Position == 0)
            {
                return null;
            }

            var (teamIndex, questionIndex) = Grid.GetCell(Position - 1);
            var team = assignedTeams[teamIndex];

            return (team, questionIndex, GetAnswer(team.Id, questionIndex));
        }
    }

    [Inject] private ScorerService SessionService { get; set; } = null!;

    private ScorerTexts T => texts;

    [Inject] private ToastService ToastService { get; set; } = null!;

    #endregion Private Properties

    #region Public Methods

    public void Dispose()
    {
        SessionService.OnHelpChanged -= HandleHelpChanged;
        SessionService.OnRoundChanged -= HandleRoundChanged;
        heartbeatCts.Cancel();
        heartbeatCts.Dispose();
        heartbeatTimer?.Dispose();

        if (isRegistered)
        {
            SessionService.Disconnect(currentScorerId, instanceId);
        }

        GC.SuppressFinalize(this);
    }

    #endregion Public Methods

    #region Protected Methods

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (currentPhase == ScoringPhase.Scoring)
        {
            try
            {
                await containerRef.FocusAsync();
            }
            catch
            {
                // Element detached or not yet focusable
            }
        }
    }

    protected override async Task OnInitializedAsync()
    {
        var targetId = !string.IsNullOrWhiteSpace(ScorerIdRoute)
            ? ScorerIdRoute
            : ScorerIdQuery;

        // Prerendering creates a throwaway instance that is disposed right after the HTTP
        // response. Registering the scorer there would be undone by its Dispose call.
        if (!RendererInfo.IsInteractive)
        {
            isLoading = !string.IsNullOrWhiteSpace(targetId);
            return;
        }

        SessionService.OnHelpChanged += HandleHelpChanged;
        SessionService.OnRoundChanged += HandleRoundChanged;

        await LoadLanguageAsync();

        if (!string.IsNullOrWhiteSpace(targetId))
        {
            inputScorerId = targetId.Trim();
            await ConnectAsync();
        }
    }

    #endregion Protected Methods

    #region Private Methods

    private static string GetDotClass(bool? val) => val switch
    {
        true => "btn-success",
        false => "btn-danger",
        null => "btn-outline-secondary"
    };

    private static void IgnoreKey()
    {
        // The language select takes its keys itself, the handler only stops them reaching the page
    }

    private async Task ChangeLanguageAsync(ChangeEventArgs e)
    {
        var code = e.Value?.ToString();

        if (code is null
            || !ScorerLanguages.Codes.Contains(code))
        {
            return;
        }

        SetLanguage(code);

        try
        {
            await Js.InvokeVoidAsync(
                identifier: "pqmLanguage.set",
                args: [code]);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
        {
            // The choice then only lasts until the page is closed
        }
    }

    private void ChangeScorerId()
    {
        if (isRegistered)
        {
            SessionService.Disconnect(currentScorerId, instanceId);
        }

        isRegistered = false;
        isPractice = false;
        preview = null;
        round = null;
        roundContent = null;
        assignment = null;
        assignedTeams = [];
        recordedAnswers.Clear();
        currentPhase = ScoringPhase.Connect;
    }

    private async Task ConnectAsync()
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(inputScorerId))
        {
            errorMessage = texts["Connect.Invalid"];
            return;
        }

        isLoading = true;
        // Tokens are lower case, phone keyboards like to capitalize the first letter
        currentScorerId = inputScorerId
            .Trim()
            .ToLowerInvariant();

        try
        {
            // Reject unknown IDs first, a registered station would show up on the host dashboards
            var state = await LiveQuizService.GetStateAsync(currentScorerId);
            var isKnownStation = state.Preview != null
                || (state.Round != null && state.Assignment != null);

            if (!isKnownStation)
            {
                errorMessage = texts["Connect.Unknown"];
                currentPhase = ScoringPhase.Connect;
                return;
            }

            // Register before loading the assignment so the station shows as online
            // even while it waits for the host to start a round.
            isRegistered = true;
            StartHeartbeat();

            await LoadAssignmentAsync();
        }
        catch (Exception ex)
        {
            errorMessage = texts.Format(
                key: "Connect.Error",
                args: [ex.Message]);
            isRegistered = false;
            currentPhase = ScoringPhase.Connect;
        }
        finally
        {
            isLoading = false;
        }
    }

    private void ContinueSheet()
    {
        if (DateTime.UtcNow - sheetBreakStarted < sheetBreakDelay)
        {
            return;
        }

        isSheetBreak = false;
    }

    private bool? GetAnswer(Guid teamId, int qIndex)
    {
        return recordedAnswers.TryGetValue((teamId, qIndex), out var val) ? val : null;
    }

    private bool? GetCurrentAnswer()
    {
        if (CurrentTeam == null)
        {
            return null;
        }

        return GetAnswer(CurrentTeam.Id, currentQuestionIndex);
    }

    private int GetTeamScore(Guid teamId)
    {
        var sum = 0;
        for (var q = 0; q < questionCount; q++)
        {
            if (GetAnswer(teamId, q) == true)
            {
                sum++;
            }
        }
        return sum;
    }

    private void GoToFirstOpen()
    {
        if (Grid.FindOpen(
            afterPosition: -1,
            isOpenChecker: IsOpen) is not { } position)
        {
            return;
        }

        (currentTeamIndex, currentQuestionIndex) = Grid.GetCell(position);
        SetPhase(ScoringPhase.Scoring);
    }

    private void HandleHelpChanged()
    {
        _ = InvokeAsync(StateHasChanged);
    }

    private async Task HandleKeyDown(KeyboardEventArgs e)
    {
        if (currentPhase == ScoringPhase.Scoring)
        {
            switch (e.Key.ToLowerInvariant())
            {
                case "y":
                case "j":
                case "r":
                case "1":
                    await RecordAnswerAsync(true);
                    break;

                case "n":
                case "f":
                case "0":
                case "2":
                    await RecordAnswerAsync(false);
                    break;

                case "arrowright":
                case "enter":
                case " ":
                    NavigateNext();
                    break;

                case "arrowleft":
                case "backspace":
                    NavigatePrevious();
                    break;

                case "m":
                    SetMode(mode == ScoringMode.ByQuestion
                        ? ScoringMode.ByTeam
                        : ScoringMode.ByQuestion);
                    break;

                case "o":
                    SetPhase(ScoringPhase.Overview);
                    break;
            }
        }
        else if (currentPhase == ScoringPhase.Overview)
        {
            if (e.Key == "Escape" || e.Key.Equals(
                value: "b",
                comparisonType: StringComparison.InvariantCultureIgnoreCase))
            {
                SetPhase(ScoringPhase.Scoring);
            }
        }
    }

    private void HandleRoundChanged()
    {
        if (!isRegistered)
        {
            return;
        }

        _ = InvokeAsync(async () =>
        {
            try
            {
                await LoadAssignmentAsync();
            }
            catch (Exception ex)
            {
                errorMessage = texts.Format(
                    key: "Round.ReloadFailed",
                    args: [ex.Message]);
            }

            StateHasChanged();
        });
    }

    private bool IsOpen(int teamIndex, int questionIndex)
    {
        return GetAnswer(
            teamId: assignedTeams[teamIndex].Id,
            qIndex: questionIndex) is null;
    }

    private void JumpToCell(int teamIndex, int questionIndex)
    {
        currentTeamIndex = teamIndex;
        currentQuestionIndex = questionIndex;
        SetPhase(ScoringPhase.Scoring);
    }

    private async Task LoadAssignmentAsync()
    {
        var state = await LiveQuizService.GetStateAsync(currentScorerId);

        preview = state.Preview;

        if (state.Round == null || state.Assignment == null || state.AssignedTeams.Count == 0)
        {
            // Practice goes on until a real round assigns this station
            if (isPractice)
            {
                return;
            }

            round = null;
            roundContent = null;
            assignment = null;
            assignedTeams = [];
            newTeamsHint = null;
            recordedAnswers.Clear();
            SetPhase(ScoringPhase.Waiting);
            return;
        }

        if (isPractice)
        {
            ResetPractice();
            ToastService.ShowSuccess(texts.Format(
                key: "Practice.Ended",
                args: [state.Round.Name]));
        }

        var isNewRound = round?.Id != state.Round.Id;
        var previousTeamIds = assignedTeams.Select(t => t.Id).ToHashSet();
        var previousCurrentTeamId = CurrentTeam?.Id;

        round = state.Round;
        roundContent = state.Content;
        assignment = state.Assignment;
        assignedTeams = state.AssignedTeams;
        questionCount = round.Length;

        recordedAnswers.Clear();
        foreach (var answer in state.ExistingAnswers)
        {
            recordedAnswers[(answer.TeamId, answer.QuestionIndex)] = answer.Value.GetScore() > 0;
        }

        if (isNewRound)
        {
            newTeamsHint = null;
            currentTeamIndex = 0;
            currentQuestionIndex = 0;

            // A reopened or reloaded page of a finished station starts at the overview,
            // otherwise it would count as still scoring on the dashboard
            var isComplete = assignedTeams.Count * questionCount <= recordedAnswers.Count;

            var phase = state.ExistingAnswers.Count == 0
                ? ScoringPhase.SortSheets
                : isComplete
                    ? ScoringPhase.Overview
                    : ScoringPhase.Scoring;

            // A page that is reloaded in the middle of the round continues at the first gap
            if (phase == ScoringPhase.Scoring
                && Grid.FindOpen(
                    afterPosition: -1,
                    isOpenChecker: IsOpen) is { } firstOpen)
            {
                (currentTeamIndex, currentQuestionIndex) = Grid.GetCell(firstOpen);
            }

            SetPhase(phase);
        }
        else
        {
            // Teams registered during the round are inserted alphabetically, the scorer needs the neighbor sheet
            var addedTeamNames = assignedTeams
                .Select((team, index) => (Team: team, Index: index))
                .Where(x => !previousTeamIds.Contains(x.Team.Id))
                .Select(x => x.Index == 0
                    ? texts.Format(
                        key: "Team.OnTop",
                        args: [x.Team.Name])
                    : texts.Format(
                        key: "Team.After",
                        args: [x.Team.Name, assignedTeams[x.Index - 1].Name]))
                .ToArray();

            if (addedTeamNames.Length > 0)
            {
                var added = string.Join(", ", addedTeamNames);
                newTeamsHint = newTeamsHint == null ? added : $"{newTeamsHint}, {added}";
            }

            // Keep the scorer on the sheet in hand, insertions above it shift the index
            if (previousCurrentTeamId is { } currentTeamId)
            {
                var index = assignedTeams.FindIndex(t => t.Id == currentTeamId);
                if (index >= 0)
                {
                    currentTeamIndex = index;
                }
            }

            ReportProgress();
        }
    }

    private async Task LoadLanguageAsync()
    {
        var code = ScorerLanguages.Codes[0];

        try
        {
            // The saved choice wins, then the language of the device
            code = await Js.InvokeAsync<string>(
                identifier: "pqmLanguage.get",
                args: [ScorerLanguages.Codes]);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
        {
            // Without the browser the first language stays
        }

        SetLanguage(code);
    }

    private ScoringType MapPhase(ScoringPhase phase) => isPractice ? ScoringType.Practicing : phase switch
    {
        ScoringPhase.SortSheets => ScoringType.Sorting,

        ScoringPhase.Scoring => ScoringType.Scoring,

        ScoringPhase.Overview => ScoringType.Reviewing,

        _ => ScoringType.Idle
    };

    private void MoveTo(int position)
    {
        var previousPosition = Position;
        var previousTeamIndex = currentTeamIndex;

        (currentTeamIndex, currentQuestionIndex) = Grid.GetCell(position);

        isSheetBreak = mode == ScoringMode.ByTeam
            && position > previousPosition
            && currentTeamIndex != previousTeamIndex;

        if (isSheetBreak)
        {
            sheetBreakStarted = DateTime.UtcNow;
        }

        ReportProgress();
    }

    /// <summary>Next open cell behind the current one, the overview with the remaining gaps if there is none.</summary>
    private void MoveToNextOpen()
    {
        if (Grid.FindOpen(
            afterPosition: Position,
            isOpenChecker: IsOpen) is { } position)
        {
            MoveTo(position);
        }
        else
        {
            SetPhase(ScoringPhase.Overview);
        }
    }

    /// <summary>Next cell in the order of the mode, the overview behind the last one.</summary>
    private void NavigateNext()
    {
        // The notice of a new sheet comes first, the keys and the arrow button only confirm it
        if (isSheetBreak)
        {
            ContinueSheet();
            return;
        }

        var position = Position + 1;

        if (position >= Grid.Count)
        {
            SetPhase(ScoringPhase.Overview);
            return;
        }

        MoveTo(position);
    }

    private void NavigatePrevious()
    {
        var position = Position - 1;

        if (position >= 0)
        {
            MoveTo(position);
        }
    }

    private async Task RecordAnswerAsync(bool isCorrect)
    {
        if (round == null
            || CurrentTeam == null
            || isSheetBreak)
        {
            return;
        }

        var roundId = round.Id;
        var teamId = CurrentTeam.Id;
        var qIdx = currentQuestionIndex;

        var hadPrevious = recordedAnswers.TryGetValue((teamId, qIdx), out var previous);
        recordedAnswers[(teamId, qIdx)] = isCorrect;

        // Cells that are already answered (e.g. a sheet scored by team) are skipped
        MoveToNextOpen();

        if (isPractice)
        {
            return;
        }

        try
        {
            await LiveQuizService.RecordAnswerAsync(
                roundId: roundId,
                teamId: teamId,
                questionIndex: qIdx,
                isCorrect: isCorrect,
                scorerId: currentScorerId);

            SessionService.NotifyAnswerRecorded();
        }
        catch (Exception ex)
        {
            // Roll back the optimistic update
            if (hadPrevious)
            {
                recordedAnswers[(teamId, qIdx)] = previous;
            }
            else
            {
                recordedAnswers.Remove((teamId, qIdx));
            }

            ToastService.ShowError(texts.Format(
                key: "Scoring.SaveFailed",
                args: [ex.Message]));
        }
    }

    private void ReportProgress()
    {
        if (!isRegistered)
        {
            return;
        }

        SessionService.ReportProgress(
            scorerId: currentScorerId,
            instanceId: instanceId,
            phase: MapPhase(currentPhase),
            roundId: isPractice ? null : round?.Id,
            questionIndex: currentQuestionIndex,
            teamIndex: currentTeamIndex);
    }

    /// <summary>Drops the practice data without reporting, a real round or the waiting page follows.</summary>
    private void ResetPractice()
    {
        isPractice = false;
        isPracticeHintShown = false;
        round = null;
        roundContent = null;
        assignedTeams = [];
        recordedAnswers.Clear();
        newTeamsHint = null;
        currentTeamIndex = 0;
        currentQuestionIndex = 0;
    }

    private void SetLanguage(string code)
    {
        language = code;
        texts = new ScorerTexts(code);
    }

    /// <summary>Switching keeps the cell, only the order of the next ones changes.</summary>
    private void SetMode(ScoringMode newMode)
    {
        mode = newMode;
        isSheetBreak = false;
    }

    private void SetPhase(ScoringPhase phase)
    {
        currentPhase = phase;

        if (phase != ScoringPhase.Scoring)
        {
            isSheetBreak = false;
        }

        ReportProgress();
    }

    private void StartHeartbeat()
    {
        if (heartbeatTimer != null)
        {
            return;
        }

        var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        var token = heartbeatCts.Token;
        heartbeatTimer = timer;

        _ = Task.Run(async () =>
        {
            try
            {
                while (await timer.WaitForNextTickAsync(token))
                {
                    // Keeps this page online; an unchanged position does not outrank
                    // a newer page of the same scorer, see ScorerService.GetStatus
                    await InvokeAsync(ReportProgress);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        });
    }

    private void StartPractice()
    {
        isPractice = true;
        isPracticeHintShown = false;
        round = PracticeRound.CreateRound(texts);
        roundContent = PracticeRound.CreateContent(texts);
        assignedTeams = PracticeRound.CreateTeams(
            previewTeams: preview?.Teams,
            texts: texts);
        questionCount = round.Length;
        recordedAnswers.Clear();
        newTeamsHint = null;
        currentTeamIndex = 0;
        currentQuestionIndex = 0;

        SetPhase(ScoringPhase.SortSheets);
    }

    private void StartScoring(ScoringMode startMode)
    {
        mode = startMode;
        isSheetBreak = false;
        currentTeamIndex = 0;
        currentQuestionIndex = 0;

        // The modes are explained once more where the scorer practices them
        isPracticeHintShown = isPractice;

        SetPhase(ScoringPhase.Scoring);
    }

    private void StopPractice()
    {
        ResetPractice();
        SetPhase(ScoringPhase.Waiting);
    }

    /// <summary>Calls the quizmaster, a second tap cancels the call.</summary>
    private void ToggleHelp()
    {
        if (!isRegistered)
        {
            return;
        }

        if (IsHelpRequested)
        {
            SessionService.ClearHelp(currentScorerId);
            return;
        }

        var label = assignment?.Label ?? preview?.Label ?? currentScorerId;

        // The quizmaster sees at once that the call comes from a practice run
        SessionService.RequestHelp(
            scorerId: currentScorerId,
            label: isPractice ? $"{label} (practice)" : label);
    }

    #endregion Private Methods
}
