using System.Collections.Generic;
using UnityEngine;

namespace HouseParty
{
    // One typeface for the whole game: Jua (SIL Open Font License), in Resources/Party.
    // Replace that file to change every HUD, card, menu, title and speech bubble at once.
    public static class PartyFont
    {
        static Font round;

        public static Font Round
        {
            get
            {
                if (round) return round;
                round = Resources.Load<Font>("Party/Jua-Regular");
                if (!round) return null;
                // Jua has no ellipsis, middle dot or arrows. Let the system fonts supply them.
                var names = new List<string>(round.fontNames ?? new string[0]);
                foreach (string fallback in new[] { "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "NanumGothic", "Arial Unicode MS", "Arial" })
                    if (!names.Contains(fallback)) names.Add(fallback);
                round.fontNames = names.ToArray();
                return round;
            }
        }
    }
}
