// NPC Minds - secrets. Close friends and family know each other's secrets and may tell a trusted player.
// The player can then keep quiet, blackmail the owner (action "pay_silence"), or spread it around town.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcSecrets
    {
        public const string PaySilence = "pay_silence";
        const int TrustToTell = 40, ExposeOpinion = -40, BlackmailOpinion = -15, MaxHush = 3;

        static readonly Regex Words = new Regex(@"[A-Za-z']{5,}");

        /// <summary>Adds what this person knows (a friend's secret) or fears (the player knows theirs) to the prompt.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p.SecretKnown && !string.IsNullOrEmpty(p.Secret))
            {
                sb.Append("\nTHE STRANGER KNOWS YOUR SECRET (").Append(p.Secret).Append(")");
                if (p.SecretOut)
                    sb.Append(" and told the whole town. You are ashamed and furious with them.");
                else
                    sb.Append(". You are nervous around them: deny it, plead, threaten, or offer gold to keep them quiet. Only once they agree ")
                      .Append("to stay silent for gold use action \"").Append(PaySilence).Append("\" with gift_gold = the sum.")
                      .Append(p.HushPaid > 0 ? " You have already paid them " + p.HushPaid + " time(s); you hate them for it." : "");
                return;
            }
            NpcProfile other = KnownBy(p);
            if (other == null)
                return;
            sb.Append("\nYou know a secret about ").Append(other.Name).Append(": ").Append(other.Secret)
              .Append(". Keep it unless the stranger is a trusted friend who asks about ").Append(First(other.Name))
              .Append(". If you do tell it, add \"reveal\":\"").Append(other.Name).Append("\" to your JSON.");
        }

        /// <summary>Handles a told secret, hush money, and the player spreading a secret. Returns a line for the player, or "".</summary>
        public static string OnReply(NpcProfile p, NpcReply r, string playerLine)
        {
            string extra = "";
            if (!string.IsNullOrEmpty(r.Reveal))
            {
                NpcProfile owner = NpcProfileStore.FindByName(p.Region, p.Town, r.Reveal);
                bool close = owner != null && p.Disposition >= TrustToTell && NpcCircle.Close(p, owner);
                // #region agent log
                NpcHandover.Dbg("H16", "secret reveal", "{\"teller\":" + NpcHandover.Q(p.Name) + ",\"owner\":" + NpcHandover.Q(r.Reveal) + ",\"close\":" + NpcHandover.B(close) + "}");
                // #endregion
                // Reason: only a close, trusting friend or relative can know and tell someone's secret.
                if (close && owner != p && !owner.SecretKnown && !string.IsNullOrEmpty(owner.Secret))
                {
                    owner.SecretKnown = true;
                    NpcProfileStore.AddMemory(p, "I told the stranger " + owner.Name + "'s secret. I hope I do not regret it.");
                    Note(owner.Name + " of " + owner.Town + ": " + owner.Secret + " (told by " + p.Name + ")");
                    extra = "(You learned " + owner.Name + "'s secret. It is in your notebook.)";
                }
            }
            if (r.Action == PaySilence)
            {
                r.Action = "none";
                extra = Join(extra, Hush(p, r.GiftGold));
            }
            return Join(extra, Spread(p, playerLine));
        }

        static string Hush(NpcProfile p, int asked)
        {
            if (!p.SecretKnown || p.SecretOut || p.HushPaid >= MaxHush || p.Gold < 10)
                return "";
            int gold = Mathf.Clamp(asked > 0 ? asked : 50, 10, Mathf.Min(p.Gold, 300));
            p.Gold -= gold;
            p.HushPaid++;
            GameManager.Instance.PlayerEntity.GoldPieces += gold;
            p.Disposition = Mathf.Clamp(p.Disposition + BlackmailOpinion, -100, 100);
            p.Fear = Mathf.Min(100, p.Fear + 20);
            p.Anger = Mathf.Min(100, p.Anger + 25);
            NpcProfileStore.AddMemory(p, "The stranger made me pay " + gold + " gold to keep my secret.");
            NpcTreatment.Note(p, NpcTreatment.Blackmail, -20, "made you pay " + gold + " gold to keep your secret");
            // Reason: squeezing someone too often pushes them to strike back - they tell the guards they are being blackmailed.
            if (p.HushPaid >= MaxHush)
            {
                TownState t = NpcWorldStore.Town(p.Region, p.Town);
                t.Standing -= 5;
                NpcWorldStore.AddEvent(t, p.Name + " told the guards the stranger has been blackmailing them.");
                return "(" + p.Name + " pays " + gold + " gold - and you hear they went to the guards about you.)";
            }
            return "(" + p.Name + " pays you " + gold + " gold to keep quiet.)";
        }

        /// <summary>The player repeats someone's secret to another person: it spreads through the town.</summary>
        static string Spread(NpcProfile listener, string playerLine)
        {
            if (string.IsNullOrEmpty(playerLine))
                return "";
            foreach (NpcProfile o in NpcProfileStore.AllInTown(listener.Region, listener.Town))
            {
                if (o == listener || !o.SecretKnown || o.SecretOut || o.Status == "dead" ||
                    playerLine.IndexOf(First(o.Name), System.StringComparison.OrdinalIgnoreCase) < 0 || Shared(o.Secret, playerLine) < 2)
                    continue;
                o.SecretOut = true;
                o.Disposition = Mathf.Clamp(o.Disposition + ExposeOpinion, -100, 100);
                o.Sadness = Mathf.Min(100, o.Sadness + 40);
                o.Anger = Mathf.Min(100, o.Anger + 40);
                o.FeelingWhy = o.AngerWhy = o.SadWhy = "the stranger told the town my secret";
                NpcProfileStore.AddMemory(o, "The stranger told everyone my secret. I will never forgive it.");
                NpcProfileStore.AddMemory(listener, "The stranger told me " + o.Name + "'s secret: " + o.Secret);
                TownState t = NpcWorldStore.Town(o.Region, o.Town);
                NpcWorldStore.AddEvent(t, "Whispers spread through " + o.Town + " about " + o.Name + ": " + o.Secret);
                NpcCircle.Spread(o, ExposeOpinion, "the stranger shamed " + First(o.Name) + " before the whole town");
                return "(Word of " + o.Name + "'s secret will be all over " + o.Town + " by nightfall.)";
            }
            return "";
        }

        /// <summary>A close friend, relative or spouse of p whose secret the player does not know yet, or null.</summary>
        static NpcProfile KnownBy(NpcProfile p)
        {
            if (p.Disposition < TrustToTell)
                return null;
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
            {
                if (o != p && !o.SecretKnown && o.Status != "dead" && !string.IsNullOrEmpty(o.Secret) && NpcCircle.Close(p, o))
                    return o;
            }
            return null;
        }

        static int Shared(string secret, string line)
        {
            int n = 0;
            foreach (Match m in Words.Matches(secret ?? ""))
                if (line.IndexOf(m.Value, System.StringComparison.OrdinalIgnoreCase) >= 0) n++;
            return n;
        }

        static void Note(string text)
        {
            if (GameManager.Instance.PlayerEntity != null)
                NpcNotes.Add("Secret", "", text);
        }

        static string First(string name)
        {
            return (name ?? "").Split(' ')[0];
        }

        static string Join(string a, string b)
        {
            return a.Length == 0 ? b : b.Length == 0 ? a : a + " " + b;
        }
    }
}
