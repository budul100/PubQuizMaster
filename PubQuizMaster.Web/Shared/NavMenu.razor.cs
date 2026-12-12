namespace PubQuizMaster.Web.Shared;

public sealed partial class NavMenu
{
    #region Private Fields

    private bool collapseNavMenu = true;

    #endregion Private Fields

    #region Private Properties

    private string? NavMenuCssClass => collapseNavMenu
        ? "collapse"
        : null;

    #endregion Private Properties

    #region Private Methods

    private void ToggleNavMenu() => collapseNavMenu = !collapseNavMenu;

    #endregion Private Methods
}
