namespace Wildbrush.World
{
    /// <summary>
    /// Our own names, one list for each kind of place: warm and a little mysterious. All invented; none
    /// is meant to be a real place or a place from a game. A new name may be added at the end.
    /// </summary>
    public static class NameLists
    {
        public static string[] Of(PlaceKind kind)
        {
            switch (kind)
            {
                case PlaceKind.Land: return All[0];
                case PlaceKind.Lake: return All[1];
                case PlaceKind.Pond: return All[2];
                case PlaceKind.River: return All[3];
                case PlaceKind.Wood: return All[4];
                case PlaceKind.Hill: return All[5];
                case PlaceKind.Meadow: return All[6];
                case PlaceKind.Bay: return All[7];
                case PlaceKind.Island: return All[8];
                case PlaceKind.Cape: return All[9];
                case PlaceKind.Sea: return All[10];
                default: return null; // the map gives the other kinds no names of its own
            }
        }

        private static string[] Split(string list) => list.Split('|');

        // World, lake, pond, river, wood, hill, meadow, bay, island, cape, sea.
        private static readonly string[][] All =
        {
            // World
            Split("The Quiet Reaches|Lanternmoor|The Hollow Year|Emberfold|The Kindly Wilds|Mosswether|Larkhaven Country|The Slow Country|Duskmere Vale|The Unhurried Land|Fernwake|The Amber Parish|Hearthwild|The Long Evening|Thistledown Country|Wrenfold|The Painted Quiet|Candlewood Shire|The Soft Frontier|Mistlecombe|The Patient Hills|Owlglass Country|Rushlight March|The Gentle Elsewhere|Bramblewick|The Far Kitchen Window|Sleepwater Country|The Found Country|Hushlands|Teasel Reach|The Little Continent|Marigold Waste|Fogbell Country|The Wandering Acres|Cinderbloom|The Honeyed North|Stillwether|The Second Summer|Pennylight Country|The Homeward Land"),
            // Lake
            Split("Lantern Lake|The Long Mirror|Stillwater Mere|Old Kettle Lake|Heron's Looking Glass|Lake Quietus|Moonrest Water|The Slate Mere|Amberlight Lake|Lake of Small Bells|The Patient Water|Wishbone Lake|Lake Hollowsong|The Deep Teacup|Pale Sister Water|Cinderglass Lake|Loon's Rest|The Listening Mere|Lake Emberwick|Silverfoot Water|The Sleeping Basin|Drowsy Lake|Lake of the Late Sun|Foxfire Mere|The Winter Spoon|Mothwing Lake|Gloamwater|The Borrowed Sky|Lake Thimble|Riddle Mere|Candle Water|The Blue Hearth|Sorrowless Lake|Juniper Mere|Lake Farthing|The Kept Secret|Owlsreach Water|Lake Murmur|The Round Silence|Tallow Mere|Harrowbell Lake|The Still Page"),
            // Pond
            Split("Moss Pond|Teacup Water|The Tadpole Office|Button Pool|Frog's Parlour|Penny Pond|The Green Saucer|Rushlight Pool|Little Wink|Dapple Pond|The Dragonfly Yard|Thimble Pool|Nettle Dip|The Puddle Royal|Sorrel Pond|Newt Hollow|The Small Moon|Buttercup Sink|Reedling Pool|Old Bucket|The Sipping Place|Mudlark Pond|Cress Pool|The Blinking Water|Toadflax Pond|Soot Pool|The Wading Room|Plum Pond|Lily Pocket|Croak Corner|Hazel Splash|The Quiet Bowl|Minnow Basin|Snail's Rest|Clover Pool|The Mirror Crumb|Pipit Pond|Damson Dip|The Kettle Drop|Widow's Thimble|Feather Pool|Barley Pond"),
            // River
            Split("The Wandering Thread|Slowsilver Run|Mumbling Water|The Amber Run|Eelgrass Brook|The Tin Whistle|Candlewick Stream|Otterslide|The Long Ribbon|Hushing Brook|Pebblesong|The Sleepy Vein|Harebell Run|Rushlight Water|The Old Excuse|Silt and Sorrow|Fernback Stream|The Dawdle|Glimmer Beck|Kettle Run|The Chattering Girl|Moonspill Brook|Bramble Water|The Winding Question|Lark's Ribbon|Tumblestone Run|The Quick Sister|Willowmutter|Foxtail Beck|The Cold Whisper|Heronstride|Dimmet Stream|The Braided Lass|Copperleaf Run|Murmuring Jack|The Homeward Water|Nightjar Brook|The Thin Blue|Sedge Run|Gossamer Beck|The Sighing Line|Trickle-me-Home"),
            // Wood
            Split("The Hush|Owlkeeping Wood|The Tall Quiet|Lanternwood|Gloaming Forest|The Needle Court|Mothers' Pines|Deepmoss Wood|The Whispering Stand|Foxglove Shaw|The Long Shade|Ember Copse|The Drowsing Trees|Blackcap Wood|The Old Congregation|Nightjar Forest|Resin Deep|The Secret Larder|Candlepine Wood|The Murmurs|Hollowbough|The Green Dark|Wren's Cathedral|The Lost Mitten Wood|Sleeperwood|Thornlight Grove|The Kindling Stand|Fogfall Wood|The Patient Pines|Bearmuffle Forest|The Crooked Choir|Dimwillow|The Soft Ranks|Tinder Holt|The Watching Wood|Mistletoe Deep|Ravel Wood|The Evening Stand|Cobweb Shaw|The Far Rustle|Hearthsmoke Wood|The Unnamed Green"),
            // Hilltop
            Split("Old Shoulder|The Sleeping Cat|Bald Friend|Kestrel Knap|The Weather Seat|Grandfather's Hat|Cloudstool|The Long Look|Windbitten Rise|Lantern Knoll|The Stubborn Hump|Crow's Armchair|Dawnward Tor|The Humble Summit|Bilberry Crown|The Waiting Hill|Skylark Brow|The Broken Tooth|Old Elbow|Sunset Stair|The Watcher's Knee|Moonsill|Thunder Pillow|The Bare Head|Harrier's Perch|The Quiet Giant|Rowan Crest|Ninety Sighs|The Little Thunder|Heatherback|The Far Seeing|Goat's Opinion|Mizzle Top|The Round Regret|Starwatch Mound|Teller's Hill|The Folded Blanket|Whistlecap|Granny Cairn|The Last Climb|Hopewell Knob|The Drum"),
            // Meadow
            Split("Butterfly Commons|The Soft Acre|Daisyfold|The Humming Field|Larkrise Lea|The Sunny Apron|Cowslip Green|The Picnic Ground|Hare's Ballroom|Buttergrass|The Open Letter|Poppy Reckoning|The Wide Yawn|Bumble Acre|Clover Parlour|The Golden Lap|Harebell Lea|The Idle Field|Dandelion Court|Sweetgrass Hollow|The Dancing Floor|Yarrow Down|The Lazy Mile|Marigold Lea|Cricket Chapel|The Warm Quilt|Seedhead Common|The Kite Field|Meadowsweet Fold|The Napping Ground|Foxbrush Lea|The Barefoot Acre|Teasel Field|The Glad Clearing|Vetch Meadow|The Rabbit Senate|Summer's Pocket|Thrift Common|The Waving Sea|Honeyfield|The Late Light|Mouse's Prairie"),
            // Bay
            Split("Lamplighter's Bay|The Curled Hand|Driftwood Cove|Seal's Pillow|The Sheltered Ear|Shellmurmur Bay|Gull's Cradle|The Quiet Arm|Saltlick Cove|The Homecoming|Moonscoop Bay|Kelpie Hollow|The Soft Harbour|Pipit Cove|Amber Sands Bay|The Half Embrace|Cockle Bight|Lantern Cove|The Resting Tide|Oarsman's Yawn|Sandpiper Bay|The Little Forgiveness|Brine Kettle|Windless Cove|The Beckoning|Mermaid's Apron|Foghorn Bay|The Tucked Corner|Sea-thrift Cove|The Slow Tide|Candlefish Bay|The Secret Mooring|Pebble Lap|Wrack Cove|The Blue Elbow|Herring Sigh|The Waiting Shore|Barnacle Bight|Stillsand Bay|The Glad Return|Cuttle Cove|Evening Anchorage"),
            // Island
            Split("The Lone Biscuit|Wren Holm|The Green Button|Castaway's Comfort|Moss Hat Isle|The Small Kingdom|Heron Eyot|The Floating Garden|Puffin's Claim|The Stubborn Crumb|Lantern Holm|Teapot Isle|The Quiet Refuge|Adder's Cushion|The Lost Thimble|Samphire Rock|The Hermit's Loaf|Otter Holm|The Far Stepping Stone|Bramble Isle|The Sleeping Turtle|Gorse Eyot|The Once Upon|Kittiwake Holm|The Round Hope|Seapink Isle|The Forgotten Picnic|Mallow Eyot|The Little Elsewhere|Cormorant's Desk|The Drifting Thought|Holm of Sighs|The Hidden Chair|Plover Isle|The Last Mitten|Eider Holm|The Marooned Hill|Sedge Isle|The Pocket Wild|Nobody's Orchard|The Grey Pudding|Starling Eyot"),
            // Cape
            Split("The Pointing Finger|Cape Longing|Gannet Nose|The Last Lamp Head|Farewell Point|The Brave Chin|Wavebreak Ness|Cape Patience|The Stone Prow|Curlew Point|The Watching Head|Tern Spur|The Lonely Elbow|Cape Kindle|Spindrift Ness|The Old Keel|Salt Beard Point|Cape Hearsay|The Far Toe|Fulmar Head|The Headstrong|Lookfar Point|The Windward Nib|Cape Evensong|Shag Rock Ness|The Sailor's Sigh|Beacon Spur|The Jutting Truth|Petrel Point|Cape Homesick|The Grey Thumb|Skua Head|The Bitter Snout|Lantern Ness|The Tide's Argument|Cape Morrow|Sea Holly Point|The Bowsprit|Mizzen Head|Cape Softly|The Outstretched|Razorbill Nose"),
            // Sea
            Split("The Murmuring Sea|The Lamplit Deep|Sea of Slow Letters|The Pewter Ocean|The Wide Forgetting|Sea of Small Hours|The Salt Quiet|The Grey Lullaby|The Tumbled Blue|Sea of Lost Buttons|The Long Breathing|The Glasswater Sea|The Sighing Deep|Sea of Paper Boats|The Dreaming Main|The Cold Lantern Sea|The Open Question|Sea of Far Bells|The Herring Road|The Restless Quilt|The Amber Ocean|Sea of Second Thoughts|The Hushing Deep|The Moonward Sea|The Old Grumble|Sea of Kind Weather|The Silver Acres|The Unsent Sea|The Fogbound Main|Sea of Wandering Lights|The Deep Welcome|The Kettle Sea|The Bluest Elsewhere|Sea of Quiet Oars|The Evening Water|The Great Shrug|Sea of Whistling Shells|The Homesick Ocean|The Soft Horizon|Sea of the Last Gull|The Slumbering Tide|The Endless Teacup"),
        };
    }
}
