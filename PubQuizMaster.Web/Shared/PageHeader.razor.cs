using Microsoft.AspNetCore.Components;

namespace PubQuizMaster.Web.Shared;

/// <summary>Heading of a page: title on the left, actions on the right.</summary>
public sealed partial class PageHeader
{
    #region Public Properties

    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;

    [Parameter] public RenderFragment? TitleSuffix { get; set; }

    #endregion Public Properties
}
