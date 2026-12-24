using System;
using System.Collections.Generic;
using Hexpunk.Core;

namespace Hexpunk.View
{
    /// The city's social network. People joke about what is really going on, so every post is also feedback.
    public sealed class Feed
    {
        public sealed class Post
        {
            public string Who, Text;
            public int Likes;
            /// What it is about: shown as a small chip, null for chatter.
            public Need? Need;
            public float Value;
            public District Place;
            public bool Happy;
        }

        sealed class Line
        {
            public string Text; public Func<Game, bool> When; public Need? Need; public bool Happy; public Edge? About; public float Weight;
        }

        static readonly string[] People =
        {
            "noodle_ninja", "hex_and_the_city", "granny_glitch", "bassline_bob", "neon_nina", "toastpunk", "rain_again", "lift_no_9", "404_dad", "sushi_sam",
            "vacuum_unit_7", "pigeon_official", "night_bus_ned", "cat_of_level_4", "definitely_human", "plant_mom_3000", "overclocked_olga", "kevin_from_IT", "moth_near_lamp",
            "retired_hacker", "umbrella_guy", "karaoke_kim", "drone_pilot_dee", "mildly_electric", "sock_market", "block_7_council", "the_real_ferris", "bot_or_not", "tofu_tycoon", "last_train_lea",
        };

        readonly List<Line> lines = new List<Line>();
        readonly HashSet<string> used = new HashSet<string>();
        readonly Random rng = new Random();
        int lastTurn = -9; string lastWho;

        void Add(Need need, bool happy, Edge about, Func<Game, bool> when, params string[] texts)
        {
            foreach (var t in texts) lines.Add(new Line { Text = t, When = when, Need = need, Happy = happy, About = about, Weight = happy ? 1f : 1.7f });
        }

        void Chat(bool happy, float weight, Func<Game, bool> when, params string[] texts)
        {
            foreach (var t in texts) lines.Add(new Line { Text = t, When = when, Happy = happy, Weight = weight });
        }

        static bool Low(Game g, Need n, float below = 0.55f) => g.Turn > 8 && g.Report.Needs[(int)n] < below;
        static bool High(Game g, Need n, Edge e, int size) => g.Report.Needs[(int)n] > 0.86f && g.Report.Largest(e) >= size;
        static bool Smog(Game g) { foreach (var d in g.Report.Districts) if (d.Type == Edge.Habitat && d.Smog > 0.12f) return true; return false; }
        static bool Noise(Game g) { foreach (var d in g.Report.Districts) if (d.Type == Edge.Habitat && d.Size > 3 && d.Clutter > 0.2f) return true; return false; }
        static bool Has(Game g, Landmark l) { foreach (var t in g.Board.Tiles) if (t.Card.Landmark == l) return true; return false; }
        static bool Station(Game g) { foreach (var t in g.Board.Tiles) if (t.Card.Landmark == Landmark.None && t.Card.Station) return true; return false; }

        public Feed()
        {
            Add(Need.Green, true, Edge.Park, g => High(g, Need.Green, Edge.Park, 10),
                "We have so many parks that I walked my dog for three weeks. He has a podcast now.",
                "Got lost in the park on Tuesday. I am a squirrel now. The rent is great.",
                "I was looking for parking. I found parks. Just parks.",
                "The trees glow at night, so now my plants want to go out too.",
                "Hugged a tree. It hugged back. Please check the biolab.",
                "My allergies have their own postcode now.");
            Add(Need.Green, false, Edge.Park, g => Low(g, Need.Green),
                "Saw a tree today! It was an advert for trees. I cried anyway.",
                "My plastic plant is wilting.",
                "My kid asked what grass is. I showed him a green neon sign. He is happy. I am not.",
                "The pigeon on my windowsill is now legally a park.",
                "I water the moss in my shower. We are very close.",
                "Took a deep breath of nature. It was the car freshener.");
            Add(Need.Food, true, Edge.Food, g => High(g, Need.Food, Edge.Food, 9),
                "The farm tower delivered 40 kilos of basil. I live alone. Please send pasta.",
                "My salad grew up two floors above me. We went to the same school.",
                "The tomatoes here have better lighting than my wedding photos.",
                "Ate so well this month that my chair filed a complaint.",
                "Purple light, green salad, orange soup. Dinner looks like a nightclub.");
            Add(Need.Food, false, Edge.Food, g => Low(g, Need.Food),
                "Dinner was a picture of noodles. Three stars, the screen was a bit salty.",
                "Day four of intermittent fasting. Not on purpose.",
                "The vending machine and I are in a relationship. It mostly takes.",
                "The queue for bread now has its own mayor.",
                "Found a lemon! Sold it. I own a boat now.",
                "I named my last noodle Gary. Goodbye, Gary.");
            Add(Need.Jobs, true, Edge.Industry, g => High(g, Need.Jobs, Edge.Industry, 8),
                "I have three jobs. One of them is remembering the other two.",
                "Even my robot vacuum got headhunted.",
                "They hired me while I was asking for directions.",
                "My cat has an internship. Paid. In cash. I have questions.");
            Add(Need.Jobs, false, Edge.Industry, g => Low(g, Need.Jobs, 0.65f),
                "Updated my CV. Skills: rain, waiting, waiting in the rain.",
                "Applied for a job as a lamp post. They went with someone brighter.",
                "My job is telling people there are no jobs. It is only part time.",
                "Got fired from volunteering.");
            Add(Need.Goods, true, Edge.Commerce, g => High(g, Need.Goods, Edge.Commerce, 9),
                "Bought a toaster that judges me. Ten out of ten, would be judged again.",
                "The mall is so big it has its own weather. Sunny near the shoes.",
                "Went in for milk. Came out with a kayak. The milk is in the kayak.",
                "The shop assistant hologram remembered my birthday. My mother did not.");
            Add(Need.Goods, false, Edge.Commerce, g => Low(g, Need.Goods),
                "Went to the shop and bought the shelf. It was all they had.",
                "Socks are a currency now. I am rich in lefts.",
                "The shop is open 24 hours. The products are not.",
                "New arrival at the store: hope. It sold out.",
                "My shopping list is now fan fiction.");
            Add(Need.Fun, true, Edge.Fun, g => High(g, Need.Fun, Edge.Fun, 9),
                "Went out for one drink. What year is it?",
                "The ferris wheel knows my name. I am not proud.",
                "My neighbor is a nightclub. We share a wall and a bassline.",
                "Karaoke until 6 am. My voice left the city without me.",
                "The holo club has a senior evening. Granny got banned for moshing.");
            Add(Need.Fun, false, Edge.Fun, g => Low(g, Need.Fun),
                "Friday night plans: watching the broken neon sign flicker. Season two is weaker.",
                "Invited friends over to stare at a wall. The wall was booked out.",
                "Played chess against my fridge. It cheats, but it is company.",
                "The most exciting thing this week was an elevator that went sideways.");
            Add(Need.Transit, true, Edge.Habitat, g => g.Turn > 12 && g.Report.Needs[(int)Need.Transit] > 0.9f,
                "The maglev was four seconds late. We held a vigil.",
                "Fell asleep on the train, woke up, still on time. Rude.",
                "My commute is so short that I arrive before I regret it.",
                "Visited grandma on the other side of town. Twice. Before lunch.");
            Add(Need.Transit, false, Edge.Habitat, g => Low(g, Need.Transit),
                "My commute is a hike. I have a sherpa now.",
                "Walked to work and arrived in time for yesterday's shift.",
                "The bus stop is lovely. We are still waiting for the bus. And the road.",
                "I live far from everything except myself.");

            Chat(false, 2.2f, Smog,
                "Opened the window. The window closed itself.",
                "Beautiful sunset tonight. Also this morning. Also at noon.",
                "I can taste the factory from my kitchen. Today: blueberry. Suspicious.",
                "I hung up white laundry. It is goth now.");
            Chat(false, 2f, Noise,
                "Left neighbor: a factory. Right neighbor: a disco. I am the quiet one, and I drum.",
                "Whoever planned this block was playing cards. With the cards face down.",
                "My balcony looks out on four different kinds of regret.");
            Chat(true, 1.4f, g => g.Turn > 15 && g.Mood > 0.78f,
                "Smiled at a stranger. The stranger smiled back. I am filing no complaint.",
                "My therapist says I am fine. She seemed disappointed.",
                "Everything works. I do not trust it.",
                "Moved here for a week. That was in spring.",
                "Whoever runs this city: marry me. Or at least fix my sink.");
            Chat(false, 1.8f, g => g.Turn > 12 && g.Mood < 0.52f,
                "It is raining inside my umbrella.",
                "The WELCOME sign lost a letter. Now it says WE COME. Nobody does.",
                "City motto proposal: could be worse, and probably will be.",
                "The police drone and I are on first name terms. Hi, Steve.",
                "I left a review of my street. The street replied.");
            Chat(true, 1f, g => g.Turn <= 8,
                "First! I live here now. Population: me and some guy.",
                "Moved in today. The whole city is one street. I am already lost.",
                "Bought an apartment with a view of nothing. They say it is up and coming.",
                "Asked for the city center. They pointed at my shoes.");
            Chat(true, 0.8f, g => g.Report.Pop > 600,
                "The city has {pop} people now, and all of them are in front of me in the queue.",
                "{pop} people live here and nobody returned my ladder.",
                "Statistics say {pop} residents. I counted {pop} and a raccoon.");
            Chat(true, 1.2f, Station,
                "There is a roundabout under the new station. I have been driving in it since noon. Send snacks.",
                "Changed from road to maglev without spilling my coffee. Peak civilization.");
            Chat(true, 1.6f, g => Has(g, Landmark.Biodome), "Went into the Biodome for lunch. A parrot stole my sandwich and my job.");
            Chat(true, 1.6f, g => Has(g, Landmark.NightMarket), "Night Market haul: dumplings, a used moon, more dumplings.");
            Chat(true, 1.6f, g => Has(g, Landmark.ZaibatsuSpire), "The Spire is so tall that the 80th floor has a different time zone. And better coffee.");
            Chat(true, 1.6f, g => Has(g, Landmark.OracleCore), "Asked the Oracle about my future. It said: buffering.");
        }

        public void Clear() { used.Clear(); lastTurn = -9; }

        /// Something to say after this move, or null when nobody feels like posting.
        public Post Next(Game g, List<News> news)
        {
            // Big moments get a post of their own.
            foreach (var n in news)
            {
                string t = null; bool happy = true; District place = null;
                switch (n.Kind)
                {
                    case NewsKind.EventStarted:
                        happy = n.Event.Kind == Happening.NeonFestival || n.Event.Kind == Happening.BlackMarket;
                        switch (n.Event.Kind)
                        {
                            case Happening.Blackout: t = One("The power is out. I met my neighbors. They think my name is Wi-Fi.", "Blackout. My smart fridge is just a fridge now. It is taking it badly.", "No lights. Finally saw a star. It was a drone."); break;
                            case Happening.DataStorm: t = One("My navigation says I live in the sea now. Updating my address.", "Data storm! The taxi took me to 2019. It was fine there."); break;
                            case Happening.AcidRain: t = One("My umbrella lasted four minutes. Personal best.", "Acid rain again. My car is now a convertible."); break;
                            case Happening.Buyout: t = One("My landlord got bought by his landlord. We both received a mug.", "A corp bought our district. The benches have terms and conditions now."); break;
                            case Happening.NeonFestival: t = One("I have glitter in places that were not even at the festival.", "Festival tonight! Granny is crowd surfing. Granny weighs nothing. Granny is gone."); break;
                            default: t = "A man sold me a building out of his coat. It still has people in it."; break;
                        }
                        break;
                    case NewsKind.LevelUp:
                        if (rng.NextDouble() < 0.4) { t = One("Our block got taller overnight. My penthouse is now the basement.", "They built ten floors on top of me. The elevator has a snack bar now.", "New floors! My ceiling is somebody's floor is somebody's drum kit."); place = g.Report.Districts.Find(d => d.Id == n.Value); }
                        break;
                    case NewsKind.LevelDown: happy = false; t = One("Our building lost two floors. Mine was one of them.", "The top floors are closed. The view is now a brick. Nice brick, though."); place = g.Report.Districts.Find(d => d.Id == n.Value); break;
                    case NewsKind.Perfect:
                        if (n.Value > 0 && rng.NextDouble() < 0.25) t = One("The new block fits so well that my neighbor swears it was always there. He moved in yesterday.", "Whoever placed that block also does my teeth, please.");
                        break;
                    case NewsKind.Milestone: t = $"{n.Value} people! The welcome cake was cut into {n.Value} pieces. I got a crumb with a candle."; break;
                }
                if (t != null && !used.Contains(t)) return Make(g, t, null, happy, place);
            }

            if (g.Turn - lastTurn < 3) return null;
            var open = new List<Line>(); var odds = new List<float>(); float sum = 0;
            foreach (var l in lines)
            {
                if (used.Contains(l.Text) || !l.When(g)) continue;
                // The more a need hurts, the louder people get about it.
                float w = l.Weight * (l.Need.HasValue && !l.Happy ? 1f + (0.6f - g.Report.Needs[(int)l.Need.Value]) * 4f : 1f);
                open.Add(l); odds.Add(Math.Max(0.1f, w)); sum += Math.Max(0.1f, w);
            }
            if (open.Count == 0) { if (used.Count > 25) used.Clear(); return null; }
            double x = rng.NextDouble() * sum; int k = 0;
            while (k < open.Count - 1 && (x -= odds[k]) > 0) k++;
            var pick = open[k];
            District about = null;
            if (pick.About.HasValue)
                foreach (var d in g.Report.Districts)
                {
                    if (d.Type != (pick.Happy ? pick.About.Value : Edge.Habitat)) continue;
                    if (about == null || (pick.Happy ? d.Size > about.Size : d.Needs[(int)pick.Need.Value] < about.Needs[(int)pick.Need.Value])) about = d;
                }
            return Make(g, pick.Text, pick.Need, pick.Happy, about);
        }

        string One(params string[] all) => all[rng.Next(all.Length)];

        Post Make(Game g, string text, Need? need, bool happy, District place)
        {
            used.Add(text);
            lastTurn = g.Turn;
            string who;
            do who = People[rng.Next(People.Length)]; while (who == lastWho);
            lastWho = who;
            return new Post
            {
                Who = who, Text = text.Replace("{pop}", ((int)g.Report.Pop).ToString()), Need = need, Happy = happy, Place = place,
                Value = need.HasValue ? g.Report.Needs[(int)need.Value] : 0f, Likes = 1 + rng.Next(Math.Max(3, (int)(g.Report.Pop * 0.4f))),
            };
        }
    }
}
