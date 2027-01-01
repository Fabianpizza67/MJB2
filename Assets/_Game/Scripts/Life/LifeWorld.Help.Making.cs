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

        private void HelpFurniture(MenuPage page)
        {
            FurnitureRules r = config.furniture;
            page.Line("Everything there is: in the Meubelhal, Loodskade 1, by the harbour. It is dear. Furniture shops of players are cheaper. Plain and big things are also at the wholesale desk in the harbour office.");
            page.Line("You carry a box home yourself and unpack it, or have it brought for " + Economy.Money.Format(r.delivery_cents) + ". What is in a box stands in the Homes app under your home.");
            page.Line("Putting it down: you see the real piece where you point, green when it can go there. {Placing/Rotate} or the mouse wheel turns it, {Player/Interact} puts it down, {Placing/Cancel} stops. {Placing/Snap} changes between "
                + "in line and free, for steps of a centimetre and small turns.");
            page.Line("Paintings, mirrors and shelves go on a wall, hanging lamps under the ceiling, small things on tables, shelves and worktops. A rug lies under everything. Move a table, and what stands on it goes along.");
            page.Line("Look at something at home and press {Placing/Change} to move it, pack it, or give it another colour (" + Economy.Money.Format(r.paint_cents) + ") or material (" + Economy.Money.Format(r.material_cents) + ").");
            page.Line("Posters, frames, canvases and two rugs show one of your own pictures. Hang one up, use it, and choose the picture.");
            page.Line("Do you run a company? Decorate its building in the same way: unpack furniture there, or Company app, Decorate. At most " + r.business_pieces + " pieces, in every kind of company. They stay yours, and go to your storage when you leave.");
            page.Line("Everybody who is there can use lamps, curtains, fires and televisions with {Player/Interact}. In a bed you lie down.");
            page.Line("A camera can show what it sees on a television in the same home or building: {Placing/Change} at the television, \"What it shows\". Its red light shines while a television shows it. It has no sound and only people in there can watch, until you put it on your own TV channel. At most "
                + r.most_cameras + " cameras in one home or building.");
            page.Line("A furniture company makes pieces at the workbench, or has finished ones brought by the harbour for " + Whole(r.company_import_percent) + "% of what town people pay. The Meubelhal asks " + Whole(r.store_percent) + "%.");
        }

        private void HelpTv(MenuPage page)
        {
            TvRules r = config.tv;
            page.Line("In the TV app on your phone you make your own channels, at most " + r.channels_per_player + ". It is free. Choose one of your pictures as the logo.");
            page.Line("Watching: at a television at home press {Placing/Change}, \"What it shows\". There are the channel of the town, all channels of players, and the cameras of that home.");
            page.Line("You need a camera. A video camera in your hand films what you look at, anywhere; the electronics shelf of a supermarket sells them. Cameras that hang in your own home, or in a building that your company rents, can be used from everywhere.");
            page.Line("TV app, your channel, Make a show: choose a camera and go live. You can switch between cameras, and put a title and a line of text on the screen. With the video camera in your hand {Player/Interact} opens the same page.");
            page.Line("Sound: a video camera hears people within " + Whole(r.camera_mic_metres) + " metres. Cameras that hang on a wall have no sound of their own: use a microphone in the hand, or one on a stand. You can switch all microphones of a show off.");
            page.Line("Somebody beside you can film for you: choose \"Let them film for you\", and switch to their camera when you like.");
            page.Line("Is a camera or microphone near you on air or recording? Then there is always a red sign at the top of your screen, and it says if your voice is heard. Nobody hears you on television without that sign. Walk away if you do not want it.");
            page.Line("Nobody sees the cameras in your home but you, until you put one on air yourself.");
            page.Line("Recording: a show can be kept and played again on your channel, once or again and again. At most " + r.recordings_per_player + " recordings of " + r.recording_minutes + " minutes.");
            if (Tv.HasVideos)
            {
                page.Line("A video from the internet: TV app, \"Your web videos\", send in the https link of a video file (MP4 or WebM, at most " + r.video_mb + " MB). An admin looks at it first. When it is approved you can play it on your channels. Only send what you made yourself or may use.");
            }
            page.Line("Do you see something that does not belong here? Report the channel or the recording in the TV app, or at the television. An admin can stop a channel at once.");
        }

        private void HelpDesigns(MenuPage page)
        {
            ClothesRules r = config.clothes;
            page.Line("In the Clothes designer app on your phone you draw on every kind of clothing, also shoes, hats and bags. Drawing is free. You can have " + r.most_designs + " designs.");
            page.Line("Paint on the body or on the flat pattern, or put your own pictures on it: move them, turn them, make them larger, or repeat them everywhere. Every layer can be hidden or taken away, and you can go 24 steps back.");
            page.Line("Save keeps it on your own computer, so you can go on another day. \"Finish it\" sends it to the server. Want to change a finished one? Change it under \"Go on with a design that is not finished\" and finish it again.");
            page.Line("One piece for yourself: order it at the counter of a clothing shop, for " + r.design_order_percent.ToString("0") + "% of what the plain piece costs.");
            page.Line("Do you have a clothing shop? Have " + r.crate_pieces + " pieces at a time made in the app. They come in crates outside your front door, and town people pay up to " + r.design_town_percent.ToString("0")
                + "% of the normal price for them.");
            page.Line("Nobody else can use your design. You can let other shop owners use it: type a price at your design in the app. They pay you once, and keep that right.");
            page.Line("Do you see a design that does not belong here? Press {Player/PersonMenu} in front of the person, or look at the rack, and report it.");
        }
    }
}
