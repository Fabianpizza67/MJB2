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

        private void HelpCrates(MenuPage page)
        {
            FreightRules r = config.freight;
            page.Line("Everything that is delivered stands in crates outside your front door, or outside the door of your company. Goods from a farm stand at the gate of the field.");
            page.Line("Look at a crate and press {Player/Interact} to take it in your arms, and {Player/DropItem} to put it down, anywhere. Crates go on top of each other, three high. There is no end to how many you can have.");
            page.Line("A hand truck moves 4 crates at once and a pallet cart 10. The locksmith in Lindenkade sells them. Take one in your hand and pick up, load and put down as always. Vehicles take crates too: the box truck 48.");
            page.Line("Shops, kitchens, workbenches and town workers use what stands in crates inside the building or outside its front door. You do not have to put it anywhere.");
            page.Line("Outside, for " + Whole(r.owner_hours) + " hour(s) only you can take your crate, or who lives or works with you. The clock starts when one of you is in the city. After that others can take it, but that is theft: people who see it call the police. After "
                + Whole(r.free_hours / 24f) + " days it is for everybody. So bring it inside.");
            page.Line("Selling: the crate buyer in the harbour office gives " + Whole(r.buyer_percent) + "% of what it is worth, at most " + Euro(r.buyer_day_cents) + " a day for a person.");
            page.Line("Furniture in a crate keeps its colours and what is in it. Put it down with {Placing/Build} at home.");
        }

        private void HelpBuild(MenuPage page)
        {
            FurnitureRules r = config.furniture;
            page.Line("Press {all:Placing/Build} in your own home, or in a building of your company. At the bottom of the screen you see the tools. Anywhere else that key throws what you hold.");
            page.Line("Furniture and shop things come in crates. Take the crate in your arms and go inside: you see the real piece where you look. A green outline means it fits. Is it red, then the bar says why not.");
            page.Line("Tool 1 places and moves, tool 2 puts something back in a crate, tool 3 gives it another colour (" + Economy.Money.Format(r.paint_cents) + ") or material (" + Economy.Money.Format(r.material_cents)
                + "), tool 4 copies the looks of one piece to another one for the same price.");
            page.Line("With snap on, things go neatly against walls and against each other, with their edges in one line. With snap off you place to the centimetre and turn in small steps.");
            page.Line("After you move something with the arrow keys it stays there while you look around a little. Look further away and it follows you again.");
            page.Line("Undo takes back your last steps, one by one, until you stop building. What you packed can only go back while that crate is in your arms.");
            page.Line("While you build you cannot use closets, kitchens, lamps or chairs. Going out of the door stops it.");
            KeyRows(page, BuildKeys);
        }

        private void HelpFurniture(MenuPage page)
        {
            FurnitureRules r = config.furniture;
            page.Line("Everything there is: in the Meubelhal, Loodskade 1, by the harbour. It is dear. Furniture shops of players are cheaper. Plain and big things are also at the wholesale desk in the harbour office.");
            page.Line("You carry a crate home yourself, or have it brought for " + Economy.Money.Format(r.delivery_cents) + ": then it stands outside your front door. In the Meubelhal you can also switch on \"Load what I buy into my vehicle outside\", when yours is parked there with room in it.");
            page.Line("Putting it down, moving it, packing it and painting it: take the crate inside and press {Placing/Build}. See \"Keys: building at home and in your company\".");
            page.Line("Paintings, mirrors and shelves go on a wall, hanging lamps under the ceiling, small things on tables, shelves and worktops. A rug lies under everything. Move a table, and what stands on it goes along.");
            page.Line("Posters, frames, canvases and two rugs show one of your own pictures. Hang one up, use it, and choose the picture.");
            page.Line("Do you run a company? Decorate its building in the same way, also with its shelves, racks and mannequins. At most " + r.business_pieces + " pieces of furniture, in every kind of company. They stay yours. When the company leaves the building, they stand in crates outside its door.");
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
