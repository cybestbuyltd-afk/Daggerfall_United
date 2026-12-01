// NPC Minds - one lease of a town, read from and written to its row "landlord|tenant|home|rent|due|misses|status".
// Reason: a person's key holds bars itself ("Region|Town|street|Name", sometimes with more behind the name), so a
// plain Split of the row put "Region" where the landlord was looked for and a part of a key where "open" was
// looked for: no lease was ever found again after it was written - no rent was collected, nobody was put out,
// "has a lease" was never true. The row is read from its end (five plain fields) and the two keys in front of
// them are told apart by the town they both begin with.
using System;

namespace NpcMinds
{
    public class NpcLease
    {
        public string Landlord = "", Tenant = "", Status = "";
        public int Home, Rent, Due, Miss;

        public bool Open { get { return Status == "open"; } }
        /// <summary>The town itself lets the house: there is no landlord under the roof.</summary>
        public bool ByTown { get { return Landlord == NpcResidence.TownLandlord; } }
        public bool ByPlayer { get { return Tenant == NpcPartake.PlayerTenant; } }

        /// <summary>The lease of a row, or null when the row is not a lease that can be read.</summary>
        public static NpcLease Read(string row)
        {
            if (string.IsNullOrEmpty(row))
                return null;
            string[] f = row.Split('|');
            int head = f.Length - 5;
            if (head < 2)
                return null;
            int cut = -1;
            if (f[0] == NpcResidence.TownLandlord)
                cut = 1;
            else if (f[head - 1] == NpcPartake.PlayerTenant)
                cut = head - 1;
            else
            {
                // Reason: both keys begin with the region and town of the lease - the tenant's key starts where
                // those two come again. Keys without them (two plain words) are cut in the middle.
                for (int i = 2; i + 1 < head && cut < 0; i++)
                    if (f[i] == f[0] && f[i + 1] == f[1])
                        cut = i;
                if (cut < 0 && head % 2 == 0)
                    cut = head / 2;
            }
            if (cut < 1)
                return null;
            var l = new NpcLease();
            l.Landlord = string.Join("|", f, 0, cut);
            l.Tenant = string.Join("|", f, cut, head - cut);
            if (!int.TryParse(f[head], out l.Home) || !int.TryParse(f[head + 1], out l.Rent) ||
                !int.TryParse(f[head + 2], out l.Due) || !int.TryParse(f[head + 3], out l.Miss))
                return null;
            l.Status = f[head + 4];
            return l;
        }

        public string Row()
        {
            return Landlord + "|" + Tenant + "|" + Home + "|" + Rent + "|" + Due + "|" + Miss + "|" + Status;
        }

        /// <summary>The open lease this person holds as a tenant in this row, or null.</summary>
        public static NpcLease OpenOf(string row, string tenantKey)
        {
            // Reason: asked for every person against every row - a row that does not hold the key is not read.
            if (row == null || string.IsNullOrEmpty(tenantKey) || row.IndexOf(tenantKey, StringComparison.Ordinal) < 0)
                return null;
            NpcLease l = Read(row);
            return l != null && l.Open && l.Tenant == tenantKey ? l : null;
        }

        /// <summary>An open lease in this row with this person on either side of it, or null.</summary>
        public static NpcLease OpenWith(string row, string key)
        {
            if (row == null || string.IsNullOrEmpty(key) || row.IndexOf(key, StringComparison.Ordinal) < 0)
                return null;
            NpcLease l = Read(row);
            return l != null && l.Open && (l.Tenant == key || l.Landlord == key) ? l : null;
        }
    }
}
