// Reason: core port of Custom Class Library (was a dfmod) — reusable custom class snapshot.
using System;
using DaggerfallConnect;

namespace DaggerfallWorkshop.Game.CustomClassLibrary
{
    [Serializable]
    public class SavedClassTemplate
    {
        public string Id;
        public string DisplayName;
        public string SavedUtc;
        public DFCareer Career;

        public short ReputationMerchants;
        public short ReputationCommoners;
        public short ReputationScholars;
        public short ReputationNobility;
        public short ReputationUnderworld;

        public static SavedClassTemplate FromCareer(
            DFCareer career,
            short merchants,
            short commoners,
            short scholars,
            short nobility,
            short underworld)
        {
            return new SavedClassTemplate
            {
                Id = Guid.NewGuid().ToString("N"),
                DisplayName = career != null ? career.Name : "Unnamed",
                SavedUtc = DateTime.UtcNow.ToString("o"),
                Career = career,
                ReputationMerchants = merchants,
                ReputationCommoners = commoners,
                ReputationScholars = scholars,
                ReputationNobility = nobility,
                ReputationUnderworld = underworld
            };
        }
    }
}
