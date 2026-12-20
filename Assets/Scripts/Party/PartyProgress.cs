using UnityEngine;

namespace HouseParty
{
    // Store completed endings only. A new game always starts at 21:00.
    public static class PartyProgress
    {
        static string Key(EndingId id) => "HouseParty.Endings." + id;

        public static bool IsDiscovered(EndingId id) =>
            id != EndingId.None && PlayerPrefs.GetInt(Key(id), 0) == 1;

        internal static void Record(EndingId id)
        {
            if (id == EndingId.None || IsDiscovered(id)) return;
            PlayerPrefs.SetInt(Key(id), 1);
            PlayerPrefs.Save();
        }
    }
}
