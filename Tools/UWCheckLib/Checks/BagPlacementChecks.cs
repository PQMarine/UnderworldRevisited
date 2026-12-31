using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE BAG WINDOWS AND A HIGH CHARACTER PANEL: the
    /// backpack bottom right, the panel open above it. The first bag window fits between them and goes
    /// above the backpack; the next would lie on the panel, so it starts a new column AT THE BOTTOM,
    /// left of the first. A column that
    /// only grazes the panel's edge moves the little way left and goes on.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckBagPlacement()
        {
            Check.Group("Bags: a new column at the bottom where the panel blocks the way up (UWBagPlacement)");

            const float Scale = 3f;
            const int WindowWidth = 90;
            float packWidth = WindowWidth * Scale;
            float margin = 4f * Scale;
            UWRect pack = new UWRect(1920f - margin - packWidth, margin, packWidth, 64f * Scale);

            UWBagPlacement.Result result = UWBagPlacement.Place(new UWBagPlacement.Input
            {
                ScreenWidth = 1920f,
                ScreenHeight = 1080f,
                Scale = Scale,
                PixelScale = Scale,
                Pack = pack,
                PackPlaced = false,
                PackWindowHeight = 58,
                WindowWidth = WindowWidth,
                BagHeights = new[] { 50, 90, 60, 90 },
                // The open panel at the right edge, from well above the backpack to the top.
                Panel = new UWRect(1920f - (110f * Scale), 600f, 110f * Scale, 1080f - 600f - (14f * Scale)),
                Minimap = new UWRect(0f, 0f, 0f, 0f),
                ActionBar = new UWRect(0f, 0f, 0f, 0f),
                ScreenMargin = 4,
                WindowGap = 4,
                LoadBarRows = 2
            });

            UWBagPlacement.Spot[] spots = result.Bags;

            Check.Str("bags: the backpack stays bottom right (the panel is above it)",
                result.Pack.X + " " + result.Pack.Y, pack.X + " " + pack.Y);
            Check.Bool("bags: the first window above the backpack, in its column, below the panel",
                spots[0].Right == pack.XMax && spots[0].Bottom > pack.YMax && spots[0].Bottom + (50f * Scale) <= 600f, true);
            Check.Bool("bags: the second starts a new column at the bottom, left of the first",
                spots[1].Right < pack.XMax - packWidth + 1f && spots[1].Bottom == pack.Y, true);
            Check.Bool("bags: the third goes above the second in its column",
                spots[2].Right == spots[1].Right && spots[2].Bottom > spots[1].Bottom, true);
            // The new column only grazes the panel's edge: the fourth moves the little way left of it
            // and stays on the column (no third column at the bottom).
            Check.Str("bags: the fourth, grazing the panel, moves just left of it above the third",
                spots[3].Right + " " + (spots[3].Bottom > spots[2].Bottom), (1920f - (110f * Scale) - margin) + " True");

            // The help tab: the panel wide and down to the bottom pushes the backpack left onto the
            // action bar - it climbs over the bar.
            UWRect bar = new UWRect(900f, margin, 700f, 30f * Scale);
            UWBagPlacement.Result help = UWBagPlacement.Place(new UWBagPlacement.Input
            {
                ScreenWidth = 1920f,
                ScreenHeight = 1080f,
                Scale = Scale,
                PixelScale = Scale,
                Pack = pack,
                PackPlaced = false,
                PackWindowHeight = 58,
                WindowWidth = WindowWidth,
                BagHeights = new int[0],
                Panel = new UWRect(1300f, margin, 620f, 1080f - (18f * Scale)),
                Minimap = new UWRect(0f, 0f, 0f, 0f),
                ActionBar = bar,
                ScreenMargin = 4,
                WindowGap = 4,
                LoadBarRows = 2
            });

            Check.Str("bags: pushed onto the action bar the backpack climbs over it (left of the panel)",
                (help.Pack.XMax == 1300f - margin) + " " + help.Pack.Y, "True " + (bar.YMax + margin));

            // The same with the backpack already beside the panel (the bags' view keeps it left of a
            // panel at its height): no push here, it climbs over the bar all the same.
            UWBagPlacement.Input beside = new UWBagPlacement.Input
            {
                ScreenWidth = 1920f, ScreenHeight = 1080f, Scale = Scale, PixelScale = Scale,
                Pack = new UWRect(1300f - margin - packWidth, margin, packWidth, 64f * Scale),
                PackWindowHeight = 58, WindowWidth = WindowWidth, BagHeights = new int[0],
                Panel = new UWRect(1300f, margin, 620f, 1080f - (18f * Scale)),
                ActionBar = bar, ScreenMargin = 4, WindowGap = 4, LoadBarRows = 2
            };

            Check.Str("bags: already beside the panel and on the bar, it climbs over it too",
                UWBagPlacement.Place(beside).Pack.Y.ToString(), (bar.YMax + margin).ToString());

            // A bar moved up the screen: the backpack under it stays down, and a column beside it
            // starts at the bottom, not above the bar.
            beside.ActionBar = new UWRect(900f, 900f, 700f, 30f * Scale);
            beside.BagHeights = new[] { 300, 50 };

            UWBagPlacement.Result high = UWBagPlacement.Place(beside);

            Check.Str("bags: a bar moved up leaves the backpack and the columns' start alone",
                high.Pack.Y + " " + (high.Bags[1].Bottom < 900f), margin + " True");
        }
    }
}
