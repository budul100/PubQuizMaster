using Microsoft.AspNetCore.Components;
using PubQuizMaster.Core.Records.Search;
using PubQuizMaster.Services.Common;
using PubQuizMaster.Services.Search;

namespace PubQuizMaster.Web.Pages.Search;

public sealed partial class SearchResults
    : IDisposable
{
    #region Private Fields

    private CancellationTokenSource? cts;
    private string? lastQuery;
    private int quizLimit;
    private SearchResult? result;
    private int teamLimit;

    #endregion Private Fields

    #region Public Properties

    [SupplyParameterFromQuery(Name = "q")] public string? Query { get; set; }

    #endregion Public Properties

    #region Private Properties

    [Inject] private ILogger<SearchResults> Logger { get; set; } = null!;

    [Inject] private SearchService SearchService { get; set; } = null!;

    [Inject] private ToastService ToastService { get; set; } = null!;

    #endregion Private Properties

    #region Public Methods

    public void Dispose()
    {
        cts?.Cancel();
    }

    #endregion Public Methods

    #region Protected Methods

    protected override async Task OnParametersSetAsync()
    {
        if (Query == lastQuery)
        {
            return;
        }

        lastQuery = Query;
        quizLimit = Constants.SearchPreviewSize;
        teamLimit = Constants.SearchPreviewSize;

        await SearchAsync();
    }

    #endregion Protected Methods

    #region Private Methods

    // A newer search cancels the running one, so late results never overwrite newer ones
    private async Task SearchAsync()
    {
        cts?.Cancel();
        cts = new CancellationTokenSource();
        var token = cts.Token;

        if (string.IsNullOrWhiteSpace(Query))
        {
            result = null;
            return;
        }

        try
        {
            var found = await SearchService.SearchAsync(
                text: Query.Trim(),
                quizLimit: quizLimit,
                teamLimit: teamLimit,
                ct: token);

            if (!token.IsCancellationRequested)
            {
                result = found;
            }
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            // Superseded by a newer search
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Search for '{Query}' failed.", Query);
            ToastService.ShowError($"Search failed: {ex.Message}");
        }
    }

    private async Task ShowAllQuizzesAsync()
    {
        quizLimit = Constants.SearchSizeMax;
        await SearchAsync();
    }

    private async Task ShowAllTeamsAsync()
    {
        teamLimit = Constants.SearchSizeMax;
        await SearchAsync();
    }

    #endregion Private Methods
}
