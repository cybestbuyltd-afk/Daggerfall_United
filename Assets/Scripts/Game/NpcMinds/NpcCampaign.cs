// NPC Minds - the greater tale (Living World: Main Quest).
// The pack's campaign writer draws one campaign for this character: a title, a premise, what is at stake, a
// mystery, a threat, two powers, and a trail of real places. The pack posts none of it. It is handed to our own
// story director as the backdrop of the player's stories with the townsfolk, so those stories lean toward one
// greater tale while every task is still brought by a real townsperson and really carried out. When a story
// ends, its ending goes into the history of the land (Legends).
using System.Text;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcCampaign
    {
        const int TrailSteps = 4;

        /// <summary>The campaign drawn for this character, or null.</summary>
        public static LivingMainQuest.CampaignNow Now()
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.PlayerEntity == null)
                return null;
            int h = 17;
            foreach (char ch in game.PlayerEntity.Name ?? "")
                h = h * 31 + ch;
            return LivingMainQuest.Campaign(h & 0x7fffffff);
        }

        /// <summary>For the story director: the greater tale, as a backdrop only.</summary>
        public static string Backdrop(int chapter)
        {
            LivingMainQuest.CampaignNow c = Now();
            if (c == null || c.Title.Length == 0)
                return "";
            var sb = new StringBuilder();
            sb.Append("THE GREATER TALE behind this player's stories (a backdrop: let this story lean toward it a little more with each chapter, ")
              .Append("but only through the real people and places listed below; never state it as known fact before the story has shown it): ")
              .Append(c.Title).Append(c.Subtitle.Length > 0 ? " - " + c.Subtitle : "").Append(". ").Append(c.Premise).Append(' ');
            if (c.Stakes.Length > 0) sb.Append("At stake: ").Append(c.Stakes).Append(' ');
            if (c.Mystery.Length > 0) sb.Append("The mystery: ").Append(c.Mystery).Append(' ');
            // Reason: the threat is the ending; the director hears of it only once the story is well under way.
            if (chapter >= 4 && c.Threat.Length > 0) sb.Append("The threat behind it: ").Append(c.Threat).Append(' ');
            if (c.Faction.Length > 0) sb.Append("Powers in it: ").Append(c.Faction).Append(c.Rival.Length > 0 ? " against " + c.Rival : "").Append(". ");
            sb.Append('\n');
            return sb.ToString();
        }

        /// <summary>A story of the player's has ended: it goes into the history of the land.</summary>
        public static void Ended(SagaState s)
        {
            if (s == null || s.Title.Length == 0)
                return;
            NpcLegends.Tell(s.Region, s.Town, "The story of " + s.Title + " came to its end; " + s.GiverName + " of " + s.Town + " was at the heart of it.");
        }

        /// <summary>The picture test. Nothing is changed.</summary>
        public static string Test()
        {
            LivingMainQuest.CampaignNow c = Now();
            if (c == null)
                return "ok=False the writer drew nothing";
            string trail = "";
            for (int i = 0; i < c.Steps.Count && i < TrailSteps; i++)
                trail += (i > 0 ? " ; " : "") + c.Steps[i];
            SagaState s = NpcSaga.Active;
            return "ok=" + (c.Title.Length > 0 && c.Premise.Length > 0 && c.Steps.Count > 0) + " campaign=" + c.Title + " - " + c.Subtitle + " | premise: " + c.Premise +
                   " | mystery: " + c.Mystery + " | threat: " + c.Threat + " | powers: " + c.Faction + " against " + c.Rival + " | steps " + c.Steps.Count + ": " + trail +
                   " | story now: " + (s != null ? s.Title + " chapter " + s.Chapter : "none") + " | director hears: " + Backdrop(1).Length + " letters at chapter 1, " + Backdrop(5).Length + " at chapter 5";
        }
    }
}