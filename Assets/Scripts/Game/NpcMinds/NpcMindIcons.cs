// NPC Minds - the small brass pictures of the character dossier, one for each kind of line.
// '#' is gold, '+' bronze, anything else see-through (NpcTalkArt.Picture makes the texture once).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMindIcons
    {
        static readonly string[] Sword = { "........#", ".......##", "......##.", ".....##..", "#...##...", ".#.##....", "..##.....", ".#+#.....", "#...#...." };
        static readonly string[] Shield = { "#########", "#+++#+++#", "#+++#+++#", "#########", "#+++#+++#", ".#++#++#.", "..#+#+#..", "...###...", "....#...." };
        static readonly string[] Crown = { ".........", "#...#...#", "##.###.##", "#########", "#########", "#+#+#+#+#", "#########", ".........", "........." };
        static readonly string[] Gift = { "..##.##..", ".#..#..#.", "#########", "#########", ".###+###.", ".###+###.", ".###+###.", ".###+###.", ".#######." };
        static readonly string[] Scales = { "....#....", "#########", ".#..#..#.", "#.#.#.#.#", "#.#.#.#.#", "###.#.###", "....#....", "....#....", "..#####.." };
        static readonly string[] Heart = { ".##...##.", "####.####", "#########", "#########", "#########", ".#######.", "..#####..", "...###...", "....#...." };
        static readonly string[] Hourglass = { "#########", ".#+++++#.", "..#+++#..", "...#+#...", "....#....", "...#.#...", "..#.+.#..", ".#.+++.#.", "#########" };
        static readonly string[] Book = { ".........", "###...###", "#++#.#++#", "#+++#+++#", "#+++#+++#", "#+++#+++#", "###.#.###", "...###...", "........." };
        static readonly string[] People = { ".........", "..#...#..", ".###.###.", "..#...#..", ".###.###.", "#########", "####.####", "####.####", "........." };
        static readonly string[] Flag = { "##.......", "#######..", "#+++++##.", "#+++++##.", "#######..", "#........", "#........", "#........", "#........" };
        static readonly string[] Link = { ".........", ".####....", "#....#...", "#..####..", "#.#..#.#.", ".####..#.", "..#....#.", "...####..", "........." };
        static readonly string[] Sun = { "....#....", ".#..#..#.", "..#####..", "..#+++#..", "###+++###", "..#+++#..", "..#####..", ".#..#..#.", "....#...." };
        static readonly string[] Bolt = { ".....###.", "....###..", "...###...", "..######.", "....###..", "...###...", "..##.....", ".##......", "#........" };
        static readonly string[] Skull = { ".#######.", "#########", "#..###..#", "#..###..#", "####.####", ".#######.", "..#.#.#..", "..#####..", "........." };
        static readonly string[] Drop = { "....#....", "....#....", "...###...", "..#####..", ".#######.", "#########", "#+#######", ".#+#####.", "..#####.." };
        static readonly string[] Broken = { ".##...##.", "###.#.###", "####.####", "###.#####", "####.####", ".###.###.", "..##.##..", "...#.#...", "........." };
        static readonly string[] Fork = { "#.#.#..#.", "#.#.#.##.", "#.#.#.##.", "#####.##.", "..#...##.", "..#....#.", "..#....#.", "..#....#.", "..#....#." };
        static readonly string[] Bed = { ".........", "#........", "#........", "#.##.....", "#.#######", "#########", "#+++++++#", "#.......#", "#.......#" };
        static readonly string[] Target = { "..#####..", ".#.....#.", "#..###..#", "#.#...#.#", "#.#.#.#.#", "#.#...#.#", "#..###..#", ".#.....#.", "..#####.." };
        static readonly string[] Coins = { ".........", "..#####..", ".#+++++#.", "..#####..", ".#+++++#.", "..#####..", ".#+++++#.", "..#####..", "........." };
        static readonly string[] Calendar = { ".#.....#.", "#########", "#########", "#.......#", "#.#.#.#.#", "#.......#", "#.#.#.#.#", "#.......#", "#########" };
        static readonly string[] Scroll = { ".#######.", "#.#....##", ".##....#.", "..#.##.#.", "..#....#.", "..#.##.#.", ".##....#.", "#.#....##", ".#######." };
        static readonly string[] Leaf = { "......###", "....#####", "...###+##", "..###+###", "..##+###.", ".##+###..", ".#+###...", "#.##.....", "#........" };
        static readonly string[] Wreath = { "..#...#..", ".#.....#.", "##.....##", "#.#...#.#", "##.....##", "#.#...#.#", ".##...##.", "..##.##..", "...###..." };
        static readonly string[] Head = { "..####...", ".######..", ".#######.", ".####.##.", ".#######.", "..#####..", "..####...", ".######..", "########." };
        static readonly string[] Apple = { ".....#...", "....#....", ".###.###.", "#########", "#########", "#########", "#########", ".#######.", "..##.##.." };

        static Dictionary<string, string[]> named;

        /// <summary>The picture for a line of the dossier by its words; the diamond when it has none of its own.</summary>
        public static Texture2D For(string key)
        {
            if (named == null)
                Fill();
            string[] rows;
            if (string.IsNullOrEmpty(key) || !named.TryGetValue(key.ToLowerInvariant(), out rows))
                rows = NpcTalkArt.Diamond;
            return NpcTalkArt.Picture(rows);
        }

        static void Fill()
        {
            named = new Dictionary<string, string[]>();
            named["courage"] = Sword; named["fighting"] = Sword; named["experience"] = Sword;
            named["caution"] = Shield; named["ambition"] = Crown; named["generosity"] = Gift;
            named["honesty"] = Scales; named["trade practice"] = Scales; named["empathy"] = Heart;
            named["patience"] = Hourglass; named["days idle"] = Hourglass;
            named["curiosity"] = Book; named["urge to learn"] = Book; named["pager"] = Book; named["skills"] = Book;
            named["sociability"] = People; named["loyalty"] = Flag; named["trust"] = Link;
            named["dependable"] = NpcTalkArt.Tower;
            named["joy"] = Sun; named["anger"] = Bolt; named["fear"] = Skull; named["sadness"] = Drop; named["jealousy"] = Broken;
            named["hunger"] = Fork; named["thirst"] = Drop; named["rest"] = Bed;
            named["toward their goal"] = Target; named["purse"] = Coins; named["days at work"] = Calendar;
            named["mood"] = NpcTalkArt.Mood; named["feelings"] = NpcTalkArt.Mood; named["opinion"] = NpcTalkArt.Bond;
            named["notes"] = Scroll; named["record"] = Scroll; named["overview"] = Leaf; named["progress"] = Wreath;
            named["personality"] = Head; named["body"] = Apple;
        }
    }
}
