// NPC Minds - the in-game help (J > Help): what the player can do in the world, topic by topic.
// Keep in step with NpcMinds_FEATURES.txt. {T} {J} {S} {V} are the talk, journal, settings and voice keys.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcHelpText
    {
        public const string JournalIntro =
            "Your journal is a task list, grouped like a quest log:\n" +
            "- Stories: your own main quests, chapter by chapter.\n" +
            "- Plans: what you agreed to do with people - every step, done or failed.\n" +
            "- Jobs: quests people gave you, who gave them and where to find them.\n" +
            "- Cases: the town mystery you can solve (when there is one).\n" +
            "- Promises and Leads: what you promised, and tips worth following.\n" +
            "- Finished: how your plans and stories ended.\n" +
            "Pick a task for its page: what to do now, the steps, what happened so far, and buttons to start, give up or mark it.\n" +
            "More: help, the story book, today so far, notes and every town's journal.";

        public const string StoryBookIntro =
            "Your story book is written as you play. Everything is registered the moment it happens - every town's " +
            "happenings, your deeds, fights, crimes and quests, every conversation (with the real words), your travels, " +
            "dungeons and notes. When a new day begins, the chronicler turns the day into a chapter: with AI it reads like " +
            "a novel and never invents what did not happen; without AI it is a plain chronicle.\n" +
            "- Today so far: read the day live, hour by hour.\n" +
            "- Write today's pages now: write today's chapter at once (rewritten later if more happens).\n" +
            "- Read the whole book: every chapter from the start, as one story.\n" +
            "- Export the story to a text file: saved in the NpcMinds folder under Stories, as \"<your name> - story.txt\" " +
            "(%USERPROFILE%\\AppData\\LocalLow\\Daggerfall Workshop\\Daggerfall Unity\\NpcMinds\\Stories).";

        /// <summary>The talk window's "How to talk (help)" page: short lines, as the message box shows them.</summary>
        public static readonly string[] TalkHelp =
        {
            "HOW TO TALK TO PEOPLE",
            "",
            "Type anything and press Enter. The left list asks the usual",
            "questions for you (rumors, news, work, goods...).",
            "",
            "BUY from a shopkeeper:",
            "  say: I want to buy a candle",
            "  you get the real price, then say: here is your 5 gold",
            "  bargain: too expensive, would you take 3 gold?",
            "  or pick 'Show me your goods' and click an item.",
            "",
            "SELL to a shopkeeper: 'Show me your goods' > Sell my things,",
            "  or pick 'Give or sell an item...' > Offer to sell it.",
            "",
            "GIFT: say  here, take my iron mace  (it must be in your pack),",
            "  or pick 'Give or sell an item...' > Give it as a gift.",
            "  Ask for it back: give me my iron mace back.",
            "",
            "SKILLS: pick 'Skills' for every skill they have learned,",
            "  the level, and how they came by it.",
            "",
            "WORK / QUESTS: pick 'Any work for me?' or ask for a task.",
            "  Accepted jobs show in your quest log (L) and journal (J).",
            "",
            "PLANS: ask them to do something with you",
            "  (go and warn the guards, meet me at the tavern tonight).",
            "",
            "PERSUADE: I swear / trust me.  BRIBE: I'll pay you 20 gold.",
            "Nothing changes hands by words alone - the game checks",
            "your pack, your gold and the shelves.",
        };

        public static readonly string[] Topics =
        {
            "Getting started", "Talking to people", "What they do for you", "Plans - doing things together",
            "Stories and quests", "Romance, dates and family", "Journal, story book, notes", "Reputation and town talk",
            "Persuade, bribe, monsters", "Crime, the watch, fights", "Secrets, letters, rivals", "Mysteries and crises",
            "Money and investing", "Companions and morale", "Settings, cost, memory", "Things to try"
        };

        public static List<string> Topic(int i)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            string[] text = Pages[i];
            var list = new List<string>();
            foreach (string line in text)
                list.Add(line.Replace("{T}", s.TalkKey).Replace("{J}", s.JournalKey).Replace("{S}", s.SettingsKey)
                             .Replace("{V}", NpcModSettings.VoiceKey.ToString()));
            return list;
        }

        static readonly string[][] Pages =
        {
            new[] {
                "Every person you meet has a name, a job, a home, a purse, feelings, goals and a memory of you. Their towns keep living while you travel. Talk to them in your own words - what they agree to, they DO.",
                "== Keys ==",
                "- {T}: face someone and talk - straight into the free chat.",
                "- Click someone: the normal talk window, then SPEAK FREELY...",
                "- Hold {V} (or the middle mouse button; in VR the left trigger): speak with your own voice, let go to say it. Facing someone, {V} opens the talk too.",
                "- Enter or OKAY: say what you typed. Escape: end the talk.",
                "- {J}: your journal - every task, plan, job and case, plus help, story book, notes and towns.",
                "- {S}: NPC Minds settings (AI, features, your plans, companion).",
                "No AI key? Town life, trade and simple replies still work offline." },
            new[] {
                "Type anything, like you would to a real person. Keep typing to keep talking.",
                "- Your TONE (Polite / Normal / Blunt) changes how they hear you.",
                "- They remember every talk, how long ago it was and what you did for them.",
                "- They see your armour, wounds, drawn weapon, guild ranks - even a curse.",
                "- They know your real record: lie about your deeds and a sharp one notices.",
                "- Ask for directions (or say \"mark it on my map\"): a real place is marked on your map, and a gold marker on screen leads you there with the distance. There is no guard tower - the watch patrols the streets.",
                "- Tell them news (\"thieves plan to rob the king\") and the whole town debates it.",
                "- People learn. Work makes them better at their trade; need, neighbours, the town's writings, exploring and their own ideas give them new skills - also ones nobody had before. Bio & memories and their journal page list what they can really do. A shopkeeper who has grown good at selling gives less away when you bargain. Children are taught the family's trade at home and start from it when they come of age. Ask who in town is good at something, or ask someone capable to teach you: once a day they show you their way, and where it is like a skill of yours you gain a little practice. A town with a guild hall holds classes every third day; the council page lists them.",
                "- Teach them: explain how something is done (\"I will teach you how to keep bees: ...\") and they note it as told by you - it is theirs once they have tried it.",
                "- Buttons on the left: About yourself, Any work, Rumors, News, Goods, Meal, Healing, Travel with me, Bio & memories.",
                "- TELL ME ABOUT / WHERE IS still work - the NPC says it in their own voice." },
            new[] {
                "Ask in your own words - they decide by who they are and what they think of you.",
                "- Trade: \"Show me your goods\" - real items; friends pay less.",
                "- A meal (restores fatigue), healing from priests and herbalists.",
            "- Healers keep their word: a potion they hand over is really in your pack; herbs you bring for a remedy end in that remedy.",
                "- Gifts of gold or items from close friends.",
                "- \"Travel with me\": a companion fights beside you for 2 days.",
                "- Jobs: real quests from their own lives, with a map marker and a reward.",
                "- \"Tell everyone I help anyone in need\": strangers come to ask you for help." },
            new[] {
                "When someone agrees to act with you, a real plan starts: they gather allies, go to a real building, fight real enemies, talk to someone, call the watch or run an errand on their own.",
                "- \"Gather your guildmates and meet me at the Toad and Goat at 17:00\" - they really go and wait there.",
                "- \"Go alone, don't follow me\" - they go by themselves and bring people back.",
                "- Several plans can run at once; one can wait for another (\"once X is back\").",
                "- Like a quest: what to do now is on screen (top left), the next place is marked on your map, and J > Plans shows every step and what happened so far.\n" +
                "- When it ends, a window shows what came of it: their goal moves on, people think differently of you, the town hears, a reward.",
                "- {S} > Your plans: start a waiting plan now or give one up.",
                "- If the person dies, is jailed or exiled, the plan ends and you are told why.",
                "- Friends may also come to YOU with plans: say yes and it starts." },
            new[] {
                "- A plan with a fight or a quest can grow into a living story - your own main quest, a chapter at a time (J > Stories).",
                "- Each chapter names who brings you the next task: talk to them to go on.",
                "- What happens to people becomes their problem, and they ask you: a lost keepsake in a dungeon, a beast that hurt them, a husband who never came back, rats in the house.",
                "- At most 2 NPC jobs at a time; extra offers go to your notes.",
                "- Finish a job and they tell everyone; fail it and they remember." },
            new[] {
                "- Flirt with anyone; they answer from their own heart.",
                "- Go now (\"let's go to the tavern\", \"show me your house\") or meet later at a real place and hour - stand them up and they are hurt.",
                "- Sweetheart, then partner: the house they live in becomes yours too (unless you already own one in that region) and stays yours when you marry; rest there like at home.",
                "- Marriage: when they love you and you have been together 3+ days, ask - and walk to the temple.",
                "- Court someone else and your partner may find out - jealousy has consequences.",
                "- Couples have children: a baby is in the cradle, a child stands at home, plays by their door at midday and talks like a child; at 16 they come of age, take a trade and get their one grown body.",
                "- People grow old; old age, the plague or a grave sickness nobody treats can kill. There is a funeral, kin mourn, the will is read.",
                "- One body for life: nobody's picture is ever replaced - at home, on the road or in a fight they look as you know them." },
            new[] {
                "== Journal ({J}) ==",
                "- Every town keeps a dated record of what really happened there, sorted into topics: your doings, people, crime, danger, trade and town talk.",
                "- Come back after a while and you are told how much happened.",
                "- Chapters (ribbons on the right): Quests, Plans, Leads, People, City, Events, Days, History, Townsfolk. Contents has a search over all of them and Today's page.",
                "- Townsfolk lists everyone living in the town you are standing in, children included, each family together. Open a person to see their family and their work. Leave the town and the list is the next town's.",
                "- Every single event has its own entry: what, where, the day and hour, who, and what else happened there that day.",
                "- Long entries run over pages: the arrows under the entry, PgUp / PgDn or the mouse wheel turn them; In this entry jumps to a part.",
                "- Dark red lines marked \u203A open the person, council, day or event they name; Back to ... (or Esc, right click) returns the way you came.",
                "- Events and City can be narrowed to one town and one topic; Day by Day tells each day of your journey in full.",
                "- Days count from the day this game began. A new game starts on Day 1 with empty records; each save keeps its own.",
                "== Story book ==",
                "- Everything you live through is registered as it happens: talks with their real words, deeds, fights, crimes, quests, travel, dungeons, notes and every town's happenings.",
                "- Each day becomes a chapter (AI-written, or a plain chronicle without AI).",
                "- Today so far shows the day live; Read the whole book tells it from the start.",
                "- Export the story to a text file: the whole story so far, saved in NpcMinds\\Stories (the window shows the exact path).",
                "== Notes ==",
                "- Rumours, jobs, letters, secrets, meetings and investments go to the game's notebook - each with its date, town and topic - and to J > Notes." },
            new[] {
                "- Each town has its own opinion of you, from hated to beloved (J > a town > About this town).",
                "- What one person thinks of you spreads; strong impressions become gossip.",
                "- How you treat someone reaches their family and friends.",
                "- Heroes get better prices, gifts of thanks; villains pay more and may meet bounty hunters.",
                "- Claims you make are debated; people believe, doubt and act on them." },
            new[] {
                "Your words are tested against your real skills:",
                "- Persuade (\"trust me\", \"hear me out\"): Etiquette or Streetwise and Personality.",
                "- Intimidate (\"or else\", \"last warning\"): Strength, level and Streetwise.",
                "- Bribe (\"I'll give you 30 gold to...\"): greedy people take it, honest ones are offended.",
                "- Fail to sway someone 3 times in a day and they will not be swayed again until tomorrow.",
                "== Monsters ==",
                "- Face a creature that speaks (orcs, giants, daedra, bandits...) with your weapon sheathed and press {T}: ask for passage, tell it to leave, offer gold, or ask what lurks here. Your language skill decides." },
            new[] {
                "- Only people who really saw your crime remember it; they may confront you, ask hush money or report you.",
                "- When the city watch comes for you, a message tells you why - and it goes into the town journal and your story book.",
                "- Insult or threaten people and they act as fits them: call the watch, bring a defender, fight you, or gather a mob.",
                "- A warning (\"be careful, they may kill you\") is not a threat.",
                "- Fair fights: a fighter yields when badly hurt; the same person comes back afterwards.",
                "- Kill someone and the watch comes, the town hears of it and their family never forgives you." },
            new[] {
                "- Everyone has a secret; a trusted friend may tell you. Keep it, blackmail with it - or spread it.",
                "- Friends, lovers and people waiting for your help write letters when you are away (kept in your notes).",
                "- After your third quest a rival adventurer races you for jobs and bounties - find them in taverns.",
                "- Foes who escape (or whom you spare) come back for revenge as nemeses.",
                "- Someone kidnapped is held in a dungeon by captors: beat every captor there to set them free." },
            new[] {
                "- Town mysteries: a theft or murder with three suspects. Ask people about it in your own words, then open the case (J > Cases) to accuse. Wrong, and an innocent is jailed.",
                "- Crises: plague (a healer asks you for a cure), fire, famine. Talk to people - they know what is going on.",
                "- In fights for a plan you choose: spare the leader? keep the loot?" },
            new[] {
                "- Prices follow their opinion of you and your town reputation.",
                "- Invest in a merchant, smith, cook or farmer (50+ gold, 150+ opens a stall): your share grows weekly - collect it by talking to them. A business can go bust.",
                "- Take part: donate to the town purse, support a petition or council fund, fund a shop hire, rent a room, or commission craft work - real gold moves each time.",
                "- A rented room costs 8 gold a week: it is taken from your purse on the rent day and noted in the journal; two unpaid weeks and the room is no longer yours.",
                "- Wills: someone with no family who loved you may leave you their gold." },
            new[] {
                "- \"Travel with me\": they follow you through doors and dungeons for 2 days.",
                "- Fallen companions and allies are carried home wounded - never killed.",
                "- Morale: kills raise it; being hurt, outnumbered or seeing you near death lowers it. Shaken, broken (they flee home) or inspired.",
                "- Dismiss them any time in {S}." },
            new[] {
                "- {S}: AI provider, model and key, reply length, and every feature on or off (town life, deaths & trials, romance, plans, street chatter...).",
                "- The same settings (and the keys) are on the start screen: MODS > NPC Minds > SETTINGS, and in ESC > Mod settings. All places show the same values; changes work at once, no restart.",
                "- Not set up yet (AI on, no key)? {S} opens by itself once per session. Paste your key there, or set AI replies OFF to play offline.",
                "- Cost: one AI request per reply; story chapters, letters and town debates cost one each. Free models and local AI cost nothing.",
                "- Memory belongs to each playthrough: a new game starts a fresh world, even with the same name. Who is with you right now is saved in each save game.",
                "- Clean memory ({S} top button, or Mod settings) makes everyone forget this character." },
            new[] {
                "- Ask a tavern keeper for rumours, then tell the town what you learned.",
                "- \"Gather three of your guildmates and meet me at the tavern at 17:00.\"",
                "- \"Go to the Fighters Guild yourself and bring them to me.\"",
                "- Ask a friend about someone - you may learn their secret.",
                "- Offer a merchant 100 gold for a share of their business.",
                "- Spare a beaten bandit leader and see what they do.",
                "- Read Today so far, then your story book the next morning." }
        };
    }
}
