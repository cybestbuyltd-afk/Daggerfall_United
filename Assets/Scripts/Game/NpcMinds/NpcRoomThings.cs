// NPC Minds - the plain names of the things Daggerfall puts in a room: furniture models and standing pictures.
// Reason: a person asked to describe the room could only make furniture up. Every name here is taken from the
// object lists of Daggerfall Unity's own World Data Editor (WorldDataEditorObjectData.cs: models_furniture,
// models_clutter, modelGroups, billboards_interior, billboards_lights, flatGroups). A model or picture that is
// not in this table is never named - an unknown thing is left out, it is not guessed.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcRoomThings
    {
        // Value: { singular, plural }.
        static readonly Dictionary<uint, string[]> models = new Dictionary<uint, string[]>();
        static readonly Dictionary<int, string[]> flats = new Dictionary<int, string[]>();

        static NpcRoomThings()
        {
            // Furniture (models_furniture and its groups).
            M("bed", "beds", 41000, 41001, 41002);
            M("chair", "chairs", 41100, 41101, 41102, 41103);
            M("bench", "benches", 41105, 41106, 41107, 41126, 51108, 51109);
            M("table", "tables", 41108, 41109, 41110, 41111, 41112, 41130, 51103, 51104);
            M("stool", "stools", 41113, 41114);
            M("throne", "thrones", 41122, 41123, 41104);
            M("cabinet", "cabinets", 41007, 41051);
            M("cupboard", "cupboards", 41003, 41004);
            M("chest of drawers", "chests of drawers", 41034, 41050, 41037, 41036, 41035);
            M("dresser", "dressers", 41032);
            M("lectern", "lecterns", 41024, 41020, 41021, 41022);
            M("shelf of flasks and potions", "shelves of flasks and potions", 41042, 41043, 41041, 41044);
            M("bookshelf", "bookshelves", 41006, 41019, 41026, 41015, 41018, 41025, 41014);
            M("shelf of clothes", "shelves of clothes", 41013, 41011, 41012, 41010);
            M("shelf of bottles", "shelves of bottles", 41124);
            M("empty shelf", "empty shelves", 41030);
            M("shelf of food", "shelves of food", 41040, 41029, 41039, 41027, 41046);
            M("shelf of wares", "shelves of wares", 41005, 41045);
            M("rack of weapons", "racks of weapons", 41031, 41028, 41048, 41049, 41047);
            M("corner shelf", "corner shelves", 41128);
            M("chest", "chests", 41811, 41812, 41813);
            for (uint id = 41815; id <= 41834; id++)
                M("crate", "crates", id);
            // Clutter (models_clutter and its groups).
            M("fireplace", "fireplaces", 41116, 41117);
            M("ladder", "ladders", 41409);
            M("organ", "organs", 41120);
            M("anvil", "anvils", 41118);
            M("spinning wheel", "spinning wheels", 41009);
            M("sawhorse", "sawhorses", 41125);
            M("painting", "paintings", 51115, 51116, 51117, 51118, 51119, 51120);
            for (uint id = 74800; id <= 74808; id++)
                M("carpet", "carpets", id, id + 1000);
            M("sword on the wall", "swords on the wall", 74224, 74227, 74095);
            M("axe on the wall", "axes on the wall", 74225);
            M("suit of armour", "suits of armour", 74226);
            M("crossbow on the wall", "crossbows on the wall", 74228);
            for (uint id = 42500; id <= 42571; id++)
                M("banner", "banners", id);
            // Temples and halls (models_dungeon groups that also stand in town buildings).
            M("altar", "altars", 51110, 51111, 41304, 41307, 41309, 41310, 41311, 41305, 51112, 51113, 51114);
            for (uint id = 62323; id <= 62330; id++)
                M("statue", "statues", id);

            // Standing pictures indoors (billboards_interior and flatGroups).
            F("cup", "cups", 200, 0, 1, 2, 3, 4, 5, 6);
            F("pillow", "pillows", 200, 11, 13);
            F("chair", "chairs", 200, 14);
            F("loom", "looms", 200, 15, 16);
            F("pile of coal", "piles of coal", 200, 17);
            F("cradle", "cradles", 200, 18);
            F("pile of clothes", "piles of clothes", 204, 0);
            F("pair of boots", "pairs of boots", 204, 1, 2);
            F("hat", "hats", 204, 3, 4, 5);
            F("roll of cloth", "rolls of cloth", 204, 6, 7, 8);
            F("saddle", "saddles", 204, 9);
            F("barrel", "barrels", 205, 0);
            F("alchemy bottle", "alchemy bottles", 205, 1, 2, 3, 4, 5, 6, 7);
            F("basket", "baskets", 205, 8, 9, 10);
            F("bottle", "bottles", 205, 11, 12, 13, 14, 15, 16);
            F("sack of grain", "sacks of grain", 205, 17, 18, 19, 20);
            F("chest", "chests", 205, 21, 22, 23, 24, 25, 26);
            F("wheelbarrow", "wheelbarrows", 205, 27, 28);
            F("bucket", "buckets", 205, 29, 30);
            F("flask", "flasks", 205, 31, 32, 33, 34, 35, 43);
            F("pouch", "pouches", 205, 36);
            F("pot", "pots", 205, 41);
            F("quiver", "quivers", 205, 42);
            F("sack", "sacks", 205, 44);
            F("weapon", "weapons", 207, 0, 1, 2, 3, 4, 5, 6, 7, 8, 15, 16);
            F("piece of armour", "pieces of armour", 207, 9, 10, 11, 12, 13, 14);
            F("globe", "globes", 208, 0);
            F("magnifying glass", "magnifying glasses", 208, 1, 5);
            F("bubbling potion", "bubbling potions", 208, 2);
            F("pair of scales", "pairs of scales", 208, 3);
            F("telescope", "telescopes", 208, 4);
            F("hourglass", "hourglasses", 208, 6);
            F("book", "books", 209, 0, 1, 2, 3, 4);
            F("book", "books", 216, 40);
            F("parchment", "parchments", 209, 5, 6, 7, 8, 9, 10);
            F("writing tablet", "writing tablets", 209, 11, 12, 13, 14, 15);
            F("roll of bandages", "rolls of bandages", 211, 0);
            F("quill", "quills", 211, 1);
            F("pot", "pots", 211, 2);
            F("fish", "fish", 211, 8, 9, 10, 11);
            F("sword rack", "sword racks", 211, 12);
            F("lance rack", "lance racks", 211, 13);
            F("spear rack", "spear racks", 211, 14);
            F("training dummy", "training dummies", 211, 20);
            F("rocking horse", "rocking horses", 211, 21);
            F("candle snuffer", "candle snuffers", 211, 23);
            F("smoking pipe", "smoking pipes", 211, 24, 25);
            F("training pole", "training poles", 211, 30);
            F("loaf of bread", "loaves of bread", 211, 31);
            F("rack for hanging meat", "racks for hanging meat", 211, 34);
            F("anvil", "anvils", 211, 35);
            F("meat hook", "meat hooks", 211, 36);
            F("joint of meat", "joints of meat", 211, 40);
            F("fish fillet", "fish fillets", 211, 41, 42);
            F("drape", "drapes", 211, 43, 44, 45, 46);
            F("bell", "bells", 211, 47);
            F("holy water font", "holy water fonts", 211, 49);
            F("holy icon", "holy icons", 211, 51);
            F("painting", "paintings", 211, 57);
            F("orange", "oranges", 213, 0);
            F("apple", "apples", 213, 1);
            F("potted plant", "potted plants", 213, 2, 3, 4, 5, 6);
            F("hanging plant", "hanging plants", 213, 13, 14);
            F("shovel", "shovels", 214, 0, 1);
            F("hammer", "hammers", 214, 2, 3);
            F("scoop", "scoops", 214, 4, 11);
            F("butter churn", "butter churns", 214, 5);
            F("hoe", "hoes", 214, 6);
            F("scythe", "scythes", 214, 7);
            F("coil of rope", "coils of rope", 214, 8);
            F("bellows", "bellows", 214, 9);
            F("broom", "brooms", 214, 10);
            F("brush", "brushes", 214, 12);
            F("pair of tongs", "pairs of tongs", 214, 13);
            F("pair of shears", "pairs of shears", 214, 14);
            F("pot", "pots", 218, 0, 1, 2, 3);
            F("cooking pan", "cooking pans", 218, 4);
            F("hanging spoon", "hanging spoons", 218, 6);
            F("bunch of flowers", "bunches of flowers", 254, 26, 27, 28, 29, 30, 31, 32, 33);
            F("statue", "statues", 97, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21);
            F("statuette", "statuettes", 202, 5, 6);
            F("cat", "cats", 201, 7, 8);
            F("dog", "dogs", 201, 9, 10);
            // Lights (billboards_lights).
            F("brazier", "braziers", 210, 0, 19);
            F("candle", "candles", 210, 2, 3, 4, 21);
            F("candlestick", "candlesticks", 210, 5);
            F("chandelier", "chandeliers", 210, 7, 9, 10, 23);
            F("hanging lamp", "hanging lamps", 210, 8, 11, 12, 13);
            F("hanging lantern", "hanging lanterns", 210, 22, 24, 25, 26, 27);
            F("lantern", "lanterns", 210, 14, 15);
            F("torch on the wall", "torches on the wall", 210, 16, 17, 18);
            F("standing torch", "standing torches", 210, 20);
        }

        static void M(string one, string many, params uint[] ids)
        {
            foreach (uint id in ids)
                models[id] = new[] { one, many };
        }

        static void F(string one, string many, int archive, params int[] records)
        {
            foreach (int r in records)
                flats[archive * 1000 + r] = new[] { one, many };
        }

        /// <summary>{ singular, plural } of a furniture model, or null when the table has no name for it.</summary>
        public static string[] OfModel(uint modelId)
        {
            string[] name;
            return models.TryGetValue(modelId, out name) ? name : null;
        }

        /// <summary>{ singular, plural } of a standing picture, or null when the table has no name for it.</summary>
        public static string[] OfFlat(int archive, int record)
        {
            string[] name;
            return flats.TryGetValue(archive * 1000 + record, out name) ? name : null;
        }

        /// <summary>Every name the table knows, as { singular, plural } - what a check reads a reply against.</summary>
        public static List<string[]> AllNames()
        {
            var all = new List<string[]>();
            foreach (string[] n in models.Values)
                if (!all.Exists(x => x[0] == n[0]))
                    all.Add(n);
            foreach (string[] n in flats.Values)
                if (!all.Exists(x => x[0] == n[0]))
                    all.Add(n);
            return all;
        }
    }
}
