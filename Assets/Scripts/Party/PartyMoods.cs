using System.Collections.Generic;
using UnityEngine;
using static HouseParty.Guest;

namespace HouseParty
{
    // Nothing floats over the guests' heads. When drunkenness, heat or cold reaches a new level,
    // a line with the guest's face slides in at the bottom right for a few seconds and leaves.
    public sealed partial class PartySimulationManager
    {
        const float MoodSeconds = 4.2f, MoodIn = .3f, MoodOut = .5f;

        struct Mood { public Guest Who; public string Text; public float At; }
        readonly List<Mood> moods = new();
        readonly Dictionary<Guest, Sprite> faces = new();
        int seenDrunk, seenHeat, seenCold;
        GUIStyle moodText;

        static readonly string[] Drunk = { "조금 취한 것 같다", "취한 것 같다", "많이 취한 것 같다", "취해서 곧 잠들 것 같다" };
        static readonly string[] Hot = { "조금 더운 것 같다", "더운 것 같다", "많이 더운 것 같다", "더워서 못 견딜 것 같다" };
        static readonly string[] Chilly = { "조금 추운 것 같다", "추운 것 같다", "많이 추운 것 같다" };

        void WatchMoods()
        {
            if (State == null) return;
            // Heat runs 0 to 8 and speaks at every second step: four lines in all.
            Step(Jamie, Drunk, State.Drunkenness, ref seenDrunk);
            Step(Max, Hot, State.Heat / 2, ref seenHeat);
            Step(Noah, Chilly, State.HasBlanket ? 0 : State.Cold, ref seenCold);
        }

        void Step(Guest who, string[] lines, int level, ref int seen)
        {
            if (level > seen && !State.Ended && !InCinematic)
                moods.Add(new Mood { Who = who, Text = lines[Mathf.Min(level, lines.Length) - 1], At = Time.unscaledTime });
            seen = level;
        }

        void ResetMoods()
        {
            moods.Clear();
            seenDrunk = seenHeat = seenCold = 0;
        }

        Sprite Face(Guest who)
        {
            if (faces.TryGetValue(who, out var face)) return face;
            var sheet = Resources.LoadAll<Sprite>("PartySprites/" + who.ToString().ToLowerInvariant());
            face = System.Array.Find(sheet, s => s.name == "idle_down_0");
            faces[who] = face;
            return face;
        }

        void DrawMoods(float w, float h)
        {
            moods.RemoveAll(m => Time.unscaledTime - m.At > MoodSeconds);
            if (moods.Count == 0) return;
            moodText ??= new GUIStyle(label) { font = RoundFont, fontSize = 15, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            float y = h - 43 - 58;
            // Newest at the bottom, older ones stacked above it.
            for (int i = moods.Count - 1; i >= 0 && y > 60; i--, y -= 58)
            {
                var mood = moods[i];
                float age = Time.unscaledTime - mood.At;
                float slide = 1 - Mathf.Clamp01(age / MoodIn);
                float alpha = Mathf.Clamp01((MoodSeconds - age) / MoodOut);
                string text = PartyState.NameOf((PongPlayer)mood.Who) + "는 " + mood.Text;
                float width = moodText.CalcSize(new GUIContent(text)).x + 62;
                float x = w - 14 - width + slide * slide * (width + 30);
                var before = GUI.color;
                GUI.color = new Color(1, 1, 1, alpha);
                // The line, with the round face overlapping its right end.
                var pill = new Rect(x, y + 8, width - 22, 34);
                Round(Grow(pill, 3), Ink, 20);
                Round(pill, Paper, 17);
                moodText.normal.textColor = Ink;
                GUI.Label(new Rect(pill.x + 14, pill.y, pill.width - 40, pill.height), text, moodText);
                var disc = new Rect(x + width - 50, y, 50, 50);
                Round(Grow(disc, 3), Ink, 28);
                Round(disc, Paper, 25);
                var face = Face(mood.Who);
                if (face)
                {
                    // The head is the upper part of the 48 x 48 cell.
                    var tex = face.texture;
                    var cell = face.rect;
                    float side = cell.width * .56f;
                    var uv = new Rect((cell.x + (cell.width - side) / 2) / tex.width,
                        (cell.yMax - side - cell.height * .02f) / tex.height, side / tex.width, side / tex.height);
                    GUI.DrawTextureWithTexCoords(new Rect(disc.x + 5, disc.y + 5, 40, 40), tex, uv);
                }
                GUI.color = before;
            }
        }
    }
}
