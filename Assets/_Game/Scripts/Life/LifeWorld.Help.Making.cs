namespace CityGame.Life
{
    /// <summary>The pages of the Help app about what players make themselves: pictures, designs, and decorating.</summary>
    public sealed partial class LifeWorld
    {
        private void HelpPictures(MenuPage page)
        {
            page.Line("In the Pictures app on your phone you add pictures from your own computer, in PNG or JPG. You can have " + config.pictures.most_per_player
                + ". Large ones are made smaller by themselves. Everybody who comes near sees them at once.");
            page.Line("Put a picture on an easel at home: press {Player/Interact} at it and choose one of yours. The harbour office sells easels.");
            page.Line("Do you see a picture that does not belong here? Press {Player/Interact} at it and report it. It is hidden at once, and an admin looks at it. If it was fine it comes back. "
                + "Who reports fine pictures too often cannot report for " + Whole(config.pictures.report_ban_days) + " days.");
            page.Line("If you throw a picture away, it also goes from everything that it is on.");
        }
    }
}
