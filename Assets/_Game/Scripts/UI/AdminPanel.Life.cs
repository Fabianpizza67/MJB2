using CityGame.Network;
using UnityEngine;

namespace CityGame.UI
{
    /// <summary>
    /// The tabs Items, Jobs, Police and law, Companies, Cars, Boats and races, Bikes and buses, Town, Town rules, Contracts and Freight. Each has a list, a few fields and buttons that send a console line; the server checks the rights and
    /// logs what is done. A line that starts with "?" asks for a second click.
    /// </summary>
    public partial class AdminPanel
    {
        private sealed class LifeTab
        {
            public string list;
            public string[] fields;

            /// <summary>How wide the first column of the list is.</summary>
            public float first = 150f;

            /// <summary>Text and command line; {0} to {2} are the fields.</summary>
            public string[][] buttons;
        }

        private static readonly LifeTab[] LifeTabs =
        {
            new LifeTab
            {
                list = "items", fields = new[] { "Username", "Item", "Number" },
                buttons = new[]
                {
                    new[] { "Show inventory", "inventory {0}" }, new[] { "Give", "giveitem {0} {1} {2}" }, new[] { "Take away", "takeitem {0} {1} {2}" },
                    new[] { "Not hungry", "feed {0}" }, new[] { "All items", "items" }
                }
            },
            new LifeTab
            {
                list = "jobs", fields = new[] { "Username", "Job (police, doctor, bus, port, ...)", string.Empty },
                buttons = new[]
                {
                    new[] { "Jobs of this player", "jobs {0}" }, new[] { "Give the job", "setjob {0} {1}" }, new[] { "Take the job", "clearjob {0} {1}" },
                    new[] { "Pay today now", "?forcepay {0}" }, new[] { "Chief of police: this player", "?policechief {0}" }, new[] { "No chief", "?policechief none" }, new[] { "Everybody", "jobs" }
                }
            },
            new LifeTab
            {
                list = "fines", fields = new[] { "Username or number", "Minutes", "Reason" },
                buttons = new[]
                {
                    new[] { "Fines", "fines {0}" }, new[] { "Take back fine (number)", "?refundfine {0}" }, new[] { "Record", "records {0}" },
                    new[] { "Clear record", "?clearrecord {0}" }, new[] { "Who is detained", "detentions" }, new[] { "Detain", "?sentence {0} {1} {2}" },
                    new[] { "Release", "release {0}" }, new[] { "Crime log", "crimes" }
                }
            },
            new LifeTab
            {
                list = "companies", first = 60f, fields = new[] { "Company number or name", "Euros", "Day (YYYY-MM-DD)" },
                buttons = new[]
                {
                    new[] { "Everything about it", "company {0}" }, new[] { "Freeze", "?freezecompany {0}" }, new[] { "End freeze", "unfreezecompany {0}" },
                    new[] { "Delete", "?deletecompany {0}" }, new[] { "Give money", "?givecompany {0} {1}" }, new[] { "Take money", "?takecompany {0} {1}" },
                    new[] { "Close and auction", "?closecompany {0}" }, new[] { "Auctions", "auctions" }, new[] { "Money today", "townmoney" }, new[] { "Money of a day", "townmoney {2}" },
                    new[] { "Town workers", "companyworkers {0}" }, new[] { "Market stalls", "stalls" }, new[] { "Free a stall (number)", "?freestall {0}" }, new[] { "All companies", "companies" }
                }
            },
            new LifeTab
            {
                list = "licences", fields = new[] { "Username or plate", "New price in euros", string.Empty },
                buttons = new[]
                {
                    new[] { "Licences", "licences" }, new[] { "Give licence", "givelicence {0}" }, new[] { "Take licence", "?takelicence {0}" }, new[] { "Bought cars", "boughtcars" },
                    new[] { "Set value", "?carvalue {0} {1}" }, new[] { "For sale", "caradverts" }, new[] { "End advert", "?endadvert {0}" }, new[] { "Sales", "carsales" },
                    new[] { "Stations", "stations" }, new[] { "Truck licence", "trucklicence {0} give" }, new[] { "Take truck licence", "?trucklicence {0} take" },
                    new[] { "Freight jobs", "haul" }, new[] { "End freight job", "?endhaul {0}" }, new[] { "Freight pay today", "haulday {0}" }
                }
            },
            new LifeTab
            {
                list = "boats", fields = new[] { "Username or boat number", "Kind (rowboat, motorboat, yacht)", string.Empty },
                buttons = new[]
                {
                    new[] { "All boats", "boats" }, new[] { "Give boat", "?giveboat {0} {1}" }, new[] { "Back to marina (number)", "returnboat {0}" }, new[] { "Remove (number)", "?removeboat {0}" },
                    new[] { "End rental", "?endrental {0}" }, new[] { "Races", "races" }, new[] { "Cancel race", "?cancelrace" }, new[] { "Clear records", "?clearlap {0}" }
                }
            },
            new LifeTab
            {
                list = "bikes", fields = new[] { "Username, frame or bus number", "Kind (granny, city, sport, electric)", string.Empty },
                buttons = new[]
                {
                    new[] { "All bikes", "bikes" }, new[] { "Give bike", "?givebike {0} {1}" }, new[] { "Back to rack (frame)", "returnbike {0}" }, new[] { "Remove (frame)", "?removebike {0}" },
                    new[] { "Rentals to racks", "?returnrentals" }, new[] { "All buses", "buses" }, new[] { "Reset bus (number)", "?resetbus {0}" }
                }
            },
            new LifeTab
            {
                list = "town", fields = new[] { "Percent (100 = normal, 0 = none)", string.Empty, string.Empty },
                buttons = new[]
                {
                    new[] { "People: set percent", "townpeople {0}" }, new[] { "Traffic: set percent", "towntraffic {0}" }, new[] { "Police: set percent", "townpolice {0}" },
                    new[] { "Pause all", "townpause" }, new[] { "Go on", "towngo" }, new[] { "Clear all now", "?townclear" }, new[] { "Show numbers", "town" }, new[] { "Chases now", "townchases" }
                }
            },
            new LifeTab
            {
                list = "townrules", first = 205f, fields = new[] { "Rule (select one)", "New number", string.Empty },
                buttons = new[]
                {
                    new[] { "Set this number", "?townrule {0} {1}" }, new[] { "Back to the config file", "?townrule {0} file" }, new[] { "All rules", "townrules" }
                }
            },
            new LifeTab
            {
                list = "contracts", first = 60f, fields = new[] { "Contract number or player", string.Empty, string.Empty },
                buttons = new[]
                {
                    new[] { "Read (number)", "contract {0}" }, new[] { "Of this player", "contracts {0}" }, new[] { "Delete (number)", "?deletecontract {0}" }, new[] { "All contracts", "contracts" }
                }
            },
            new LifeTab
            {
                list = "fields", first = 60f, fields = new[] { "Number of the field", string.Empty, string.Empty },
                buttons = new[]
                {
                    new[] { "Look at it", "field {0}" }, new[] { "Make it ripe", "?growfield {0}" }, new[] { "Take it back", "?freefield {0}" }, new[] { "All fields", "fields" }
                }
            },
            new LifeTab
            {
                list = "freights", first = 60f, fields = new[] { "Order number", string.Empty, string.Empty },
                buttons = new[]
                {
                    new[] { "End this order (money back)", "?endfreight {0}" }, new[] { "All orders", "freights" }, new[] { "All crates", "crates" }
                }
            },
            new LifeTab
            {
                list = "homes", first = 60f, fields = new[] { "Home number or player", "Score (300-850)", string.Empty },
                buttons = new[]
                {
                    new[] { "Homes of this player", "homes {0}" }, new[] { "Score and loans", "homemoney {0}" }, new[] { "Pause rent and loans", "?pausecosts {0}" },
                    new[] { "End the pause", "?resumecosts {0}" }, new[] { "Set score", "?setscore {0} {1}" }, new[] { "About this home", "homeinfo {0}" },
                    new[] { "Take this home (number)", "?takehome {0}" }, new[] { "All homes", "homes" }
                }
            },
            new LifeTab
            {
                list = "hospital", fields = new[] { "Username", "Part (head, leftleg, ...) and kind (cut, ...)", "How bad (1 to 3)" },
                buttons = new[]
                {
                    new[] { "Heal", "treat {0}" }, new[] { "Injure", "?injure {0} {1} {2}" }, new[] { "Make doctor", "?makedoctor {0}" }, new[] { "Make chief", "?makechief {0}" },
                    new[] { "Patient of the town", "townpatient" }, new[] { "In the street", "townpatient street" }, new[] { "Hospital now", "hospital" },
                    new[] { "Money and requests", "hospitalbudget" }
                }
            },
            new LifeTab
            {
                list = "townrules medical_", first = 270f, fields = new[] { "Rule (select one)", "New number", string.Empty },
                buttons = new[]
                {
                    new[] { "Set this number", "?townrule {0} {1}" }, new[] { "Back to the config file", "?townrule {0} file" }, new[] { "All numbers", "townrules medical_" }
                }
            },
            new LifeTab
            {
                list = "drugs", fields = new[] { "Username", string.Empty, string.Empty },
                buttons = new[]
                {
                    new[] { "Sober and not addicted", "?sober {0}" }, new[] { "Labs and users", "drugs" }
                }
            },
            new LifeTab
            {
                list = "townrules drugs_", first = 270f, fields = new[] { "Rule (select one)", "New number", string.Empty },
                buttons = new[]
                {
                    new[] { "Set this number", "?townrule {0} {1}" }, new[] { "Back to the config file", "?townrule {0} file" }, new[] { "All numbers", "townrules drugs_" }
                }
            },
            // Amounts are in euros. Income tax and what town people spend are with the town rules.
            new LifeTab
            {
                list = "townrules jobs_", first = 270f, fields = new[] { "Rule (select one)", "New number (euros)", string.Empty },
                buttons = new[]
                {
                    new[] { "Set this number", "?townrule {0} {1}" }, new[] { "Back to the config file", "?townrule {0} file" }, new[] { "Pay of jobs", "townrules jobs_" },
                    new[] { "New players", "townrules start_" }, new[] { "Cars", "townrules cars_" }, new[] { "Bikes", "townrules bikes_" }, new[] { "Boats", "townrules water_" },
                    new[] { "Homes", "townrules housing_" }, new[] { "Companies", "townrules company_" }, new[] { "Goods", "townrules goods_" }, new[] { "Cafe, supermarket", "townrules shops_" },
                    new[] { "Kitchens", "townrules kitchen_" }, new[] { "Farms", "townrules farm_" }, new[] { "Deliveries", "townrules freight_" }, new[] { "Fines, robbery", "townrules law_" },
                    new[] { "Car theft", "townrules theft_" }, new[] { "Fuel, repairs, fees", "townrules services_" }, new[] { "Furniture", "townrules furniture_" },
                    new[] { "Market", "townrules market_" }, new[] { "Races", "townrules races_" }, new[] { "Bus", "townrules transit_" }, new[] { "Police rides", "townrules transport_" }
                }
            },
            new LifeTab
            {
                list = PictureList, first = 60f, fields = new[] { "Picture number or player", "Days", string.Empty },
                buttons = new[]
                {
                    new[] { "It is fine, show it again", "keeppicture {0}" }, new[] { "Take it away for good", "?removepicture {0}" }, new[] { "All of this player", "picture {0}" },
                    new[] { "Take away all of this player", "?deletepictures {0}" }, new[] { "No reporting (days, 0 ends it)", "?reportban {0} {1}" }, new[] { "Reported pictures", PictureList }
                }
            },
            new LifeTab
            {
                list = "townrules pictures_", first = 270f, fields = new[] { "Rule (select one)", "New number", string.Empty },
                buttons = new[]
                {
                    new[] { "Set this number", "?townrule {0} {1}" }, new[] { "Back to the config file", "?townrule {0} file" }, new[] { "All numbers", "townrules pictures_" }
                }
            },
            new LifeTab
            {
                list = "channels", first = 60f, fields = new[] { "Channel number or player", "Days", string.Empty },
                buttons = new[]
                {
                    new[] { "STOP this channel now", "cutchannel {0}" }, new[] { "Let it go on", "openchannel {0}" }, new[] { "Throw it away", "?deletechannel {0}" },
                    new[] { "Channels of this player", "channels {0}" }, new[] { "No broadcasting (player, days, 0 ends it)", "?tvban {0} {1}" }, new[] { "All channels", "channels" }
                }
            },
            new LifeTab
            {
                list = "recordings", first = 60f, fields = new[] { "Recording number or player", string.Empty, string.Empty },
                buttons = new[]
                {
                    new[] { "Delete this recording", "?deleterecording {0}" }, new[] { "Recordings of this player", "recordings {0}" }, new[] { "All recordings", "recordings" }
                }
            },
            new LifeTab
            {
                list = VideoList, first = 60f, fields = new[] { "Video number or player", "Why not (when you reject)", string.Empty },
                buttons = new[]
                {
                    new[] { "Fetch it, to watch it here", "fetchvideo {0}" }, new[] { "APPROVE this copy", "?approvevideo {0}" }, new[] { "REJECT and delete it", "?rejectvideo {0} {1}" },
                    new[] { "Videos of this player", "videos {0}" }, new[] { "All videos (look again)", VideoList }
                }
            },
            new LifeTab
            {
                list = "tvreports", first = 60f, fields = new[] { "Report number", string.Empty, string.Empty },
                buttons = new[]
                {
                    new[] { "Done with this report", "closetvreport {0}" }, new[] { "All reports", "tvreports" }, new[] { "Channels", "channels" }
                }
            }
        };

        private const int ButtonsPerRow = 7;
        private const string PictureList = "pictures";
        private const string VideoList = "videos";

        private readonly string[] lifeFields = { string.Empty, string.Empty, string.Empty };
        private int lifeArmed = -1;
        private float lifeArmedUntil;

        private bool IsLifeTab => tab >= FirstLifeTab;

        private void AskLife(string line)
        {
            Send(AdminRequest.Life, line, string.Empty, string.Empty);
        }

        /// <summary>Long answers are lists; a single line is the result of a button.</summary>
        private bool OnLifeAnswer(AdminRequest request, string[] answer)
        {
            if (request != AdminRequest.Life)
            {
                return false;
            }
            if (answer.Length == 1 && lines.Length > 0)
            {
                result = answer[0];
            }
            else if (IsLifeTab)
            {
                lines = answer;
                CityGame.Tv.Scene.TvReview.Again();
            }
            return true;
        }

        private void DrawLife()
        {
            LifeTab page = LifeTabs[tab - FirstLifeTab];
            scroll = GUILayout.BeginScrollView(scroll, GUI.skin.box, GUILayout.ExpandHeight(true), GUILayout.MinHeight(page.list == VideoList ? 130f : 60f));
            for (int i = 0; i < lines.Length; i++)
            {
                string[] parts = lines[i].Split('\t');
                if (parts.Length == 1)
                {
                    GUILayout.Label(lines[i]);
                    continue;
                }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Select", GUILayout.Width(70f)))
                {
                    lifeFields[0] = parts[0];
                }
                for (int k = 0; k < parts.Length; k++)
                {
                    if (k == parts.Length - 1)
                    {
                        GUILayout.Label(parts[k]);
                    }
                    else
                    {
                        GUILayout.Label(parts[k], GUILayout.Width(k == 0 ? page.first : 130f));
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            if (page.list == PictureList)
            {
                DrawPicked();
            }
            if (page.list == VideoList)
            {
                CityGame.Tv.Scene.TvReview.Draw(long.TryParse(lifeFields[0].Trim(), out long video) ? video : 0);
            }
            GUILayout.BeginHorizontal();
            for (int i = 0; i < page.fields.Length; i++)
            {
                if (page.fields[i].Length > 0)
                {
                    lifeFields[i] = Field(page.fields[i], lifeFields[i], 60, 180f);
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            for (int i = 0; i < page.buttons.Length; i++)
            {
                if (i > 0 && i % ButtonsPerRow == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                string line = page.buttons[i][1];
                bool ask = line[0] == '?';
                bool armed = lifeArmed == tab * 100 + i && Time.unscaledTime < lifeArmedUntil;
                GUI.enabled = !line.Contains("{0}") || lifeFields[0].Trim().Length > 0;
                if (GUILayout.Button(armed ? "CONFIRM" : page.buttons[i][0]))
                {
                    if (ask && !armed)
                    {
                        lifeArmed = tab * 100 + i;
                        lifeArmedUntil = Time.unscaledTime + 15f;
                        continue;
                    }
                    lifeArmed = -1;
                    AskLife(string.Format(ask ? line.Substring(1) : line, Clean(lifeFields[0]), Clean(lifeFields[1]), Clean(lifeFields[2])));
                }
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        /// <summary>The picture with the number in the first field, also when it is hidden for everybody else.</summary>
        private void DrawPicked()
        {
            if (!long.TryParse(lifeFields[0].Trim(), out long id) || id <= 0)
            {
                GUILayout.Label("Select a picture to see it here.");
                return;
            }
            Rect at = GUILayoutUtility.GetRect(200f, 200f, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(at, CityGame.Pictures.PictureClient.Get(id), ScaleMode.ScaleToFit);
        }

        private static string Clean(string text)
        {
            return text.Trim().Replace("\"", string.Empty);
        }
    }
}
