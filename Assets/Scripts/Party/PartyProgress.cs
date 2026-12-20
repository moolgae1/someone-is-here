using UnityEngine;

namespace HouseParty
{
    // Store completed endings only. A new game always starts at 21:00.
    public static class PartyProgress
    {
        static string Key(EndingId id) => "HouseParty.Endings." + id;

        public static bool IsDiscovered(EndingId id) =>
            id != EndingId.None && PlayerPrefs.GetInt(Key(id), 0) == 1;

        // Keep the four discovery keys intact, including saves made before the epilogue.
        public static bool TrueEndingUnlocked =>
            IsDiscovered(EndingId.E1) && IsDiscovered(EndingId.E2) &&
            IsDiscovered(EndingId.E3) && IsDiscovered(EndingId.E4);

        const string EpilogueKey = "HouseParty.TrueEnding.Seen";
        internal static bool TrueEndingSeen => PlayerPrefs.GetInt(EpilogueKey, 0) == 1;

        internal static void FinishTrueEnding()
        {
            if (!TrueEndingUnlocked || TrueEndingSeen) return;
            PlayerPrefs.SetInt(EpilogueKey, 1);
            PlayerPrefs.Save();
        }

        internal static void Record(EndingId id)
        {
            if (id == EndingId.None || IsDiscovered(id)) return;
            PlayerPrefs.SetInt(Key(id), 1);
            PlayerPrefs.Save();
        }
    }
}
