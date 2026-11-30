// NPC Minds - OT-C1: physical council hall - enterable site, reception desk, posted notices (registry-backed).
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcHallPlace
    {
        const int MaxNotices = 12;

        public static Project Hall(TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return null;
            return ts.Projects.Find(x => x != null && x.Kind == NpcWorksPick.Hall && x.Status == "done");
        }

        /// <summary>Heal TemplateKey so the hall has real doors; register purpose; mark map when possible.</summary>
        public static bool EnsureEnterable(TownSim ts)
        {
            Project h = Hall(ts);
            if (h == null)
                return false;
            if (h.TemplateKey == 0)
                NpcSiteModel.Pick(h, ts);
            if (string.IsNullOrEmpty(h.Name))
                h.Name = "the town hall of " + ts.Town;
            // Reason: OT-C1 - purpose must appear in the authoritative registry.
            NpcCityRegistry.Refresh(ts, null, NpcWorldStore.Today());
            try
            {
                if (h.TemplateKey != 0)
                    NpcSiteDoors.Mark(h);
            }
            catch { }
            return h.TemplateKey != 0;
        }

        /// <summary>One clerk keeps reception at the hall while council sits (07-18).</summary>
        public static void SeatReception(TownSim ts, List<NpcProfile> folk)
        {
            SeatReception(ts, folk, NpcRoutine.Hour());
        }

        /// <summary>F-hall-remote: seat reception for a simulated sitting hour (SocietyDay / heal).</summary>
        public static void SeatReception(TownSim ts, List<NpcProfile> folk, int hour)
        {
            if (ts == null || folk == null || !NpcHallSession.HasHall(ts) ||
                !NpcHallSession.InSession(hour))
                return;
            Project h = Hall(ts);
            if (h == null || h.TemplateKey == 0)
                return;
            // Reason: F-hall-clerk — first Find ignored Skill and civic lean to the sitting council.
            NpcProfile clerk = NpcHallClerkPick.Among(folk, ts, h);
            if (clerk == null)
                return;
            clerk.WorkKey = h.TemplateKey;
            clerk.WorkName = h.Name;
            LifeState l = NpcSimStore.Life(clerk);
            l.Activity = NpcRoutine.Work;
            l.Place = h.Name + " reception";
            NpcEconomy.Doing(l, "receiving citizens at " + h.Name, "the hall receives petitions while the council sits");
        }

        /// <summary>Post a real council ruling on the hall notice board (truthful history only).</summary>
        public static void PostNotice(TownSim ts, string text)
        {
            if (ts == null || string.IsNullOrEmpty(text))
                return;
            if (ts.HallNotices == null)
                ts.HallNotices = new List<string>();
            string line = NpcWorldStore.Today() + "|" + text;
            ts.HallNotices.Add(line);
            while (ts.HallNotices.Count > MaxNotices)
                ts.HallNotices.RemoveAt(0);
            NpcSimStore.MarkDirty();
        }

        public static void AppendInspection(List<string> pages, TownSim ts)
        {
            if (pages == null || ts == null)
                return;
            Project h = Hall(ts);
            pages.Add("== Town hall ==");
            if (h == null)
            {
                pages.Add("- No town hall stands yet.");
                return;
            }
            pages.Add("- " + h.Name + " (tpl " + h.TemplateKey + ", status " + h.Status + ").");
            pages.Add("- Council hours: " + NpcHallSession.OpenHour + ":00–" + NpcHallSession.CloseHour + ":00.");
            pages.Add("- Reception: citizens may file proposals while the hall sits.");
            pages.Add("== Hall notices ==");
            if (ts.HallNotices == null || ts.HallNotices.Count == 0)
                pages.Add("- No notices posted yet.");
            else
            {
                for (int i = ts.HallNotices.Count - 1; i >= 0 && i >= ts.HallNotices.Count - 8; i--)
                {
                    string raw = ts.HallNotices[i];
                    int bar = raw != null ? raw.IndexOf('|') : -1;
                    pages.Add("- " + (bar >= 0 ? raw.Substring(bar + 1) : raw));
                }
            }
        }

        /// <summary>Chord: hall done, enterable TemplateKey, reception seatable, notices list ready.</summary>
        public static string Test(TownSim ts)
        {
            string result = "hallPlace ok=False";
            if (ts != null)
            {
                bool enter = EnsureEnterable(ts);
                Project h = Hall(ts);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ts.Region, ts.Town);
                SeatReception(ts, folk);
                NpcProfile desk = folk.Find(p => p != null && h != null && p.WorkKey == h.TemplateKey &&
                                                 p.WorkName == h.Name);
                bool recv = desk != null || !NpcHallSession.OpenNow(ts);
                if (ts.HallNotices == null)
                    ts.HallNotices = new List<string>();
                if (ts.HallNotices.Count == 0 && h != null)
                    PostNotice(ts, "The council sits at " + h.Name + " from " + NpcHallSession.OpenHour + " to " +
                               NpcHallSession.CloseHour + ".");
                bool notices = ts.HallNotices.Count > 0;
                bool ok = h != null && enter && notices && (recv || !NpcHallSession.OpenNow(ts));
                result = "hallPlace have=" + (h != null) + " enter=" + enter + " tpl=" + (h != null ? h.TemplateKey : 0) +
                         " recv=" + recv + " notices=" + ts.HallNotices.Count + " ok=" + ok;
            }
            try
            {
                string dir = Application.persistentDataPath + "/NpcMinds";
                if (!System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(dir + "/hall_place_test.txt", result);
            }
            catch { }
            return result;
        }
    }
}
