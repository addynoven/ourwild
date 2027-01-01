using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A letter or a note: what stands at its head and what it says.</summary>
    public readonly struct Letter
    {
        public readonly string Id, Title, Text;

        public Letter(string id, string title, string text)
        {
            Id = id;
            Title = title;
            Text = text;
        }
    }

    /// <summary>
    /// What the one who lived here left behind: fifteen letters in their order, a note with each plan,
    /// and ten slips of paper in ruins and camps.
    /// One voice. The map is different every time, so no letter names a direction.
    /// </summary>
    public static class Letters
    {
        /// <summary>letter_01 to letter_14 come with the days; letter_15 only when the cabin is finished.</summary>
        public const int BeforeTheEnd = 14, Last = 15;

        private static readonly List<Letter> all = new List<Letter>();
        public static IReadOnlyList<Letter> All => all;

        public static string Numbered(int number) => "letter_" + number.ToString("00");

        /// <summary>
        /// The text of a letter that lay in a ruin or a camp. Those are numbered "letter_01" and on as well, on the map
        /// and in saves, but they must not tell what the letters of the days tell.
        /// </summary>
        public static string Found(string id) => id != null && id.StartsWith("letter_", StringComparison.Ordinal) ? "note_" + id.Substring(7) : id;

        /// <summary>Never throws: an id nobody wrote is a note the weather got to.</summary>
        public static Letter Of(string id)
        {
            foreach (Letter letter in all)
                if (string.Equals(letter.Id, id, StringComparison.Ordinal))
                    return letter;
            return new Letter(id ?? "", "A faded note", "The rain got to this one. Only a drawing of a kettle is left, and it is a good kettle.");
        }

        private static void Add(string id, string title, string text) => all.Add(new Letter(id, title, text));

        static Letters()
        {
            Add("letter_01", "Before you take your boots off",
                "Hello. The door sticks, lift it a little as you push. There is dry wood if you gather it and none if you don't, which I learned the first night. " +
                "The kettle is honest but slow. Somewhere on the deck you will find my old rod. It has caught more weed than fish, but it means well. " +
                "Stay as long as you like. I did.");

            Add("letter_02", "The first week",
                "I came with one bag and a very high opinion of myself. By the third day I had burnt supper, lost a sock in the lake and apologised to a stump. " +
                "By the seventh I could tell an owl from my own stomach. Nobody here cares how fast you are. " +
                "Sit on the deck at dusk and count the rings on the water.");

            Add("letter_03", "On berries",
                "The red ones are sweet. The blue ones are sweeter and stain everything, including a shirt I was fond of. " +
                "Where the bushes grow thick you may hear something large enjoying them too. Let it finish. It was here first and it has no manners. " +
                "I wait, hum a little, and pick what is left. There is always plenty left.");

            Add("letter_04", "About the kitchen",
                "Cooking over a fire is lovely for nine days. On the tenth you want a shelf. My first stove came in two pieces and left me in a bad mood for one whole afternoon. " +
                "Stone for the hearth, clay to close the gaps, wood for everything else. " +
                "The night it first drew properly I made soup just to hear it bubble.");

            Add("letter_05", "The shed",
                "I used to hammer on the kitchen table. The table has opinions about that now, and several holes. " +
                "A bench of your own changes things. Boards come out straight, more or less. Nails come from iron, and iron comes from the cold places between the rocks. " +
                "Take a lantern. Take your time. The dark down there is only dark.");

            Add("letter_06", "A chair by the window",
                "I did not know I was tired until I had somewhere to sit that was not a log. " +
                "I put the chair where the late light comes in and drew the whole lake, badly, then again, less badly. " +
                "If you make a map, mark the places you liked. The map will not care if they are useful. I marked a very good rock.");

            Add("letter_07", "Boards on the water",
                "The big fish know exactly how far you can throw from the shore. It is insulting. A few boards out on the water settle the matter. " +
                "Where the lake is coldest and deepest there is a char who has seen me fall in twice. " +
                "I never caught it. I would like you not to tell it I said it won.");

            Add("letter_08", "A visitor",
                "Something has been at my boots. Small prints, a tidy tail, no shame at all. I saw it this morning, red as a jam lid, looking at me as if I were late. " +
                "I did not move. It did not move. After a long while it yawned and left. I have been pleased about this all day.");

            Add("letter_09", "The fox, again",
                "We have an arrangement. I leave a bit of fish at the edge of the deck and pretend not to watch. The fox pretends not to know I am pretending. " +
                "It took many evenings. You cannot hurry a friend who has four legs and good reasons. " +
                "Yesterday it slept in the sun within reach. I kept my hands to myself.");

            Add("letter_10", "The hard winter",
                "The snow came early and stayed rude. The path vanished, then the woodpile, then my good humour. " +
                "I burnt a stool. I talked to the fox through the door and I think it answered. " +
                "If the cold comes for you, gather before you need to, and keep the kettle on. Loneliness is mostly worse when you are also thirsty.");

            Add("letter_11", "Thaw",
                "Water is dripping off everything and I have never heard a finer noise. The ice on the lake groaned all night like an old man getting up, and in the morning it was gone. " +
                "I lost the porch roof and kept my nose. " +
                "I planted carrots far too soon out of pure joy. They forgave me eventually.");

            Add("letter_12", "The radio",
                "There is an old tower on the high ground, the one with the birds' nest and the bad attitude. I climbed halfway and found the works in pieces, some carried off to odd places. " +
                "Look in ruins, behind the arch, down the well side of things. " +
                "Three parts would do it. I would like to hear somebody who is not me.");

            Add("letter_13", "A voice",
                "It works. First a hiss, then a fiddle, then somebody reading tomorrow's weather as calmly as a recipe. I stood with my mouth open. " +
                "Later a voice said the ferry runs again and my sister's town has new lamps. " +
                "I have not been lonely here. I think I may be curious now, which is another thing.");

            Add("letter_14", "The door stays open",
                "I am going to see the new lamps. I have oiled the hinge, stacked what wood I had and left the plans where a curious person would look. " +
                "I am not running from anything. I was very happy here, all the way through. That is the right time to share it. " +
                "Feed the fox if it asks nicely. Yours, Ida.");

            Add("letter_15", "For whoever finished it",
                "If you are reading this by a warm stove with every room standing, then you did what I only drew on the backs of envelopes. " +
                "The house was never mine to keep. It belongs to whoever puts the kettle on. " +
                "Look up tonight, the sky sometimes does something for people who have been patient. Then carry on. There are still berries.");

            Add("plan_kitchen", "A small kitchen",
                "Drawn on a flour sack. Stove against the wall, one shelf, one hook for the pot. " +
                "You want wood, a fair heap of stone and some clay from the wet bank where your boot gets stuck. " +
                "Do not put the shelf above the stove. I did, and the jam became soup. " +
                "Good soup, but not what I meant.");

            Add("plan_workshop", "A shed with a bench",
                "Keep the bench at the height of your hip and the door wide enough for a long board and a short temper. " +
                "Wood for the walls, stone under the feet, rope, and resin to keep the weather out. " +
                "Resin sticks to fingers for two days. " +
                "I signed several things with it by accident, including the fox.");

            Add("plan_reading", "A corner to read",
                "A chair, a lamp, a desk under the window. Moss behind the boards keeps the draught off your ankles, and feathers make a cushion worth sitting on. " +
                "Feathers are found lying where the birds were careless. " +
                "Do not pluck anyone. A grouse gave me a look once that I still think about.");

            Add("plan_pier", "A few boards on the water",
                "Posts first, boards after, and never the other way round, ask my wet trousers. Stone to weigh the feet down, rope to tie what nails would split. " +
                "Stand at the end very early, when the lake smokes. " +
                "Something big turns over out there and pretends it did not.");

            Add("plan_greenhouse", "Glass against the wind",
                "Two beds, a slanting roof, and as much glass as you can bear to carry. Clay for the edging. " +
                "Carrots are patient. Potatoes are sly and come up where you did not put them. " +
                "Water in the morning. If you talk to the seedlings, keep it cheerful, they are very young.");

            Add("plan_bedroom", "A room under the roof",
                "Up the ladder, under the beams, a bed that does not rustle. Boards, cloth and more feathers than you think, then five more. " +
                "I slept there the first night with the window open and woke with a moth on my nose and the whole morning ahead. " +
                "Worth every splinter.");

            Add("plan_forge", "The little forge",
                "Scratched onto a slate. A round hearth of stone and clay, a chimney that leans away from the eaves, and bellows made from cloth and stubbornness. " +
                "Nails come out in bunches once it is hot. " +
                "Keep a bucket close. I kept mine far off and learned to run.");

            Add("plan_glasshouse", "The long glasshouse",
                "Six beds, and crystal set along the ridge to hold the warmth overnight. The crystals grow deep in the caves where the drip is loudest. " +
                "Yarrow by the door keeps the small flies away, or so I was told by someone who sold yarrow. " +
                "Tomatoes in winter. Imagine.");

            Add("plan_stars", "A window for the stars",
                "A round pane in the roof and a tube with two good lenses, ground from crystal on long evenings. " +
                "Blue flowers in a jar, because the drawing looked bare without them. " +
                "Lie on the floor first and check the view. I found the bright one that does not twinkle and said good evening.");

            // Found in ruins and camps: slips of paper, not part of the row.

            Add("note_01", "Left under a stone",
                "If you found this you also look under stones. Good. I have turned over most of them by now and can report beetles, one coin, and a great deal of underneath. " +
                "I leave a note now and then, so that the next one who looks is not disappointed.");

            Add("note_02", "A list",
                "Things to bring next time: a second pair of socks. A spoon. Less soup. The small knife, not the good one. Something to sit on. " +
                "I wrote the same list last spring and left it on the table then too. The stump here is a fine seat once you stop expecting a chair.");

            Add("note_03", "Rain, second day",
                "It has rained since yesterday and I have run out of things to think about the weather. The roof leaks in three places and I own two cups. I moved the third place to my hat. " +
                "When it stops there will be mushrooms, and I shall pretend that I planned to wait.");

            Add("note_04", "About the path",
                "I marked the way with little piles of stones. Somebody has been knocking them over, and I suspect the deer, who know the way already. So I have stopped. " +
                "You get lost here very slowly, and in good company. Sooner or later there is water, and along the water there is home.");

            Add("note_05", "To whoever built this",
                "I ate my bread against your wall today. It is a good wall. It has kept the wind off for longer than anybody remembers your name, which I think you would have liked. " +
                "I put back the one stone that had come loose. It is the one that does not quite match.");

            Add("note_06", "On being quiet",
                "I sat so still this evening that a small bird took me for furniture. It stayed a while, said what it thought of me, and left. My foot had gone to sleep long before. " +
                "I would do it again tomorrow, but with a cushion, and facing the other way, because of the sun.");

            Add("note_07", "Owed",
                "Borrowed from this place: one rope, one tin lid, half a candle. I looked for somebody to ask and there was only an owl, who raised the matter several times. " +
                "I have left a jar of honey in exchange. If the jar is empty, that was the bear, and I owe you for the jar too.");

            Add("note_08", "Night, no moon",
                "My lantern went out on the way back and I stood about feeling sorry for myself. Then my eyes got used to it. There is far more light in the dark than they tell you. " +
                "I walked home without the lantern and only met one tree. We were both polite about it.");

            Add("note_09", "A good day",
                "Nothing happened today. I mended a strap, watched a cloud get caught on the hill and work itself loose, and had an apple. I am writing it down because nobody ever does. " +
                "The days when something happens look after themselves. This one seemed worth keeping, so here it is.");

            Add("note_10", "For the next cold morning",
                "There was ice in the kettle and I had words with it. Then the sun came over the trees and every twig had a light on it, and I forgot what I had been complaining about. " +
                "Put your gloves inside your shirt at night. It is the only clever thing I know.");
        }
    }
}
