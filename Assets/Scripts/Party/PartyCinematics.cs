using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static HouseParty.Guest;

namespace HouseParty
{
    // Two scripted moments on the first night after loading the scene.
    //   Intro   : black → 5 % light, Dylan's line at the closet, he goes downstairs,
    //             the room brightens over five seconds and the ghost drifts out of the closet.
    //   Descent : the first time the ghost reaches the ground floor everything but the ghost
    //             turns grey and stops, the ghost speaks, the clock drops in and colour returns.
    // The party clock stays at 21:00 until the second one ends. Esc or Enter skips either.
    public sealed partial class PartySimulationManager
    {
        enum Cine { None, Intro, Descent, TrueEnding, Ending }

        [Header("Cinematics")]
        [SerializeField] string introLine = "이....이러려던 건 아니었어...";
        [SerializeField] string descentLine = "파티가 끝나기 전에...";
        [SerializeField, UnityEngine.Range(0f, 1f)] float introLight = .05f;
        [SerializeField, Min(.1f)] float brightenSeconds = 5f;

        const float FadeIn = 1.2f, LineHold = 3.8f, DylanWalk = 3.5f, GhostRise = 3.5f;
        const float GreyIn = .3f, GhostLineAt = .5f, GhostLineHold = 2.9f, ClockDrop = .7f, ColourBack = 1.8f;

        Cine cine;
        float cineT, clockIn = 1f, ghostChars;
        bool clockHeld, introPlayed, descentPlayed, introSpoke, dylanLeaving;
        SpriteRenderer shade, ghostView;
        Vector3 ghostHome, ghostFrom;
        Volume grade;
        ColorAdjustments tone;

        public bool InCinematic => cine != Cine.None;
        // The host stands still at the closet instead of waving his welcome.
        public bool InIntro => cine == Cine.Intro;
        // False while the first night waits for the ghost to come downstairs.
        public bool ClockRunning => !clockHeld;

        float IntroEnd => FadeIn + LineHold + DylanWalk + brightenSeconds;

        void BeginIntro()
        {
            if (TakeTrueEndingReplay()) return;
            if (introPlayed || ghost == null) return;
            introPlayed = true;
            ghostView = ghost.GetComponent<SpriteRenderer>();
            if (!ghostView) return;
            cine = Cine.Intro;
            cineT = 0;
            clockHeld = true;
            clockIn = 0;
            introSpoke = dylanLeaving = false;
            ghostHome = ghost.transform.position;
            ghostFrom = map.Closet_2F.position + new Vector3(0, -.75f, 0);
            ghostFrom.z = ghostHome.z;
            ghost.transform.position = ghostFrom;
            GhostAlpha(0);
            this[Dylan].Teleport((Vector2)map.Closet_2F.position + new Vector2(.44f, -1.85f), 2);
            Shade(1);
        }

        /// <summary>Jump to the playable state. Tests call this before driving the clock.</summary>
        public void SkipCinematics()
        {
            if (cine == Cine.Intro) EndIntro();
            if (cine == Cine.Descent) EndDescent();
            clockHeld = false;
            clockIn = 1;
        }

        void UpdateCinematic()
        {
            WatchMoods();
            WatchEnding();
            if (cine == Cine.None || cine == Cine.Ending) return;
            if (cine == Cine.TrueEnding) { UpdateTrueEnding(); return; }
            var kb = Keyboard.current;
            bool skip = kb != null && (kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
            cineT += Time.unscaledDeltaTime;
            if (cine == Cine.Intro)
            {
                if (skip || cineT >= IntroEnd) { EndIntro(); return; }
                float t = cineT;
                if (t < FadeIn) { Shade(Mathf.Lerp(1, 1 - introLight, t / FadeIn)); return; }
                if (!introSpoke)
                {
                    introSpoke = true;
                    Shade(1 - introLight);
                    Log(Dylan, introLine);
                    Dialogue?.Invoke(this[Dylan], introLine);
                }
                t -= FadeIn + LineHold;
                if (t < 0) return;
                var dylan = this[Dylan];
                if (!dylanLeaving)
                {
                    dylanLeaving = true;
                    Move(dylan, Place.Guard);
                }
                dylan.Walk(TimeInMinutes + Mathf.Clamp01(t / DylanWalk));
                t -= DylanWalk;
                if (t < 0) return;
                Shade(Mathf.Lerp(1 - introLight, 0, t / brightenSeconds));
                // The ghost appears over the last stretch of the brightening.
                float rise = Mathf.Clamp01((t - (brightenSeconds - GhostRise)) / GhostRise);
                rise = rise * rise * (3 - 2 * rise);
                ghost.transform.position = Vector3.Lerp(ghostFrom, ghostHome, rise);
                GhostAlpha(rise);
                return;
            }

            if (skip || cineT >= GhostLineAt + GhostLineHold + ColourBack) { EndDescent(); return; }
            Saturation(-100 * Mathf.Clamp01(cineT / GreyIn));
            ghostChars = Mathf.Max(0, cineT - GhostLineAt) * 9;
            float after = cineT - GhostLineAt - GhostLineHold;
            if (after < 0) return;
            clockIn = Mathf.Clamp01(after / ClockDrop);
            Saturation(-100 * (1 - Mathf.Clamp01(after / ColourBack)));
        }

        void EndIntro()
        {
            var dylan = this[Dylan];
            if (!dylanLeaving) Move(dylan, Place.Guard);
            dylan.Walk(TimeInMinutes + 1);
            Shade(0);
            if (ghost)
            {
                ghost.transform.position = ghostHome;
                GhostAlpha(1);
            }
            cine = Cine.None;
        }

        // Called the first time the ghost arrives downstairs on the first night.
        bool BeginDescent()
        {
            if (descentPlayed || !clockHeld || !ghostView) return false;
            descentPlayed = true;
            cine = Cine.Descent;
            // He arrives facing the stairs. Turn him to the room for his line.
            ghost.GetComponent<PartySprite>()?.FaceFront();
            cineT = ghostChars = 0;
            clockIn = 0;
            return true;
        }

        void EndDescent()
        {
            Saturation(0);
            cine = Cine.None;
            clockHeld = false;
            clockIn = 1;
            FirstVisit();
        }

        void FirstVisit()
        {
            if (State.Visited) return;
            State.Visited = true;
            if (CanBlockStairs) Pulse(Dylan, "D61");
        }

        void GhostAlpha(float alpha)
        {
            if (!ghostView) return;
            var c = ghostView.color;
            c.a = alpha;
            ghostView.color = c;
        }

        // A black sheet in front of the world. Speech bubbles live on the UI canvas above it.
        void Shade(float alpha)
        {
            if (!shade)
            {
                if (alpha <= 0) return;
                var white = Texture2D.whiteTexture;
                shade = new GameObject("Cinematic shade").AddComponent<SpriteRenderer>();
                shade.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                    new Vector2(.5f, .5f), white.width);
                shade.sharedMaterial = speaker.sharedMaterial;
                var layers = SortingLayer.layers;
                shade.sortingLayerID = layers[layers.Length - 1].id;
                shade.sortingOrder = 32000;
            }
            shade.enabled = alpha > 0;
            shade.color = new Color(0, 0, 0, alpha);
            var cam = Camera.main;
            if (!cam || alpha <= 0) return;
            float height = 2 * cam.orthographicSize + 2;
            shade.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0);
            shade.transform.localScale = new Vector3(height * cam.aspect + 2, height, 1);
        }

        // Camera colour grade. UI and OnGUI are drawn after it, so they keep their colour.
        void Saturation(float value)
        {
            try
            {
                if (!grade)
                {
                    if (value == 0) return;
                    grade = new GameObject("Cinematic grade").AddComponent<Volume>();
                    grade.isGlobal = true;
                    grade.priority = 100;
                    var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                    tone = profile.Add<ColorAdjustments>(true);
                    grade.sharedProfile = profile;
                    var cam = Camera.main;
                    if (cam) cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                }
                grade.enabled = value != 0;
                tone.saturation.Override(value);
            }
            catch (Exception error)
            {
                Debug.LogWarning("채도 효과를 적용하지 못했습니다. " + error.Message, this);
            }
        }

        static float EaseOutBack(float t)
        {
            const float c = 1.70158f;
            t -= 1;
            return 1 + (c + 1) * t * t * t + c * t * t;
        }

        // Letterbox, the coloured ghost over the grey scene, and the ghost's line.
        void DrawCinematic(float w, float h, float scale)
        {
            Fill(new Rect(0, 0, w, 43), Color.black);
            Fill(new Rect(0, h - 43, w, 43), Color.black);
            small.normal.textColor = new Color(1, 1, 1, .45f);
            GUI.Label(new Rect(w - 150, h - 34, 140, 24), "Esc  건너뛰기", small);
            small.normal.textColor = Paper;
            var cam = Camera.main;
            if (cine != Cine.Descent || !cam || !ghostView || !ghostView.sprite) return;

            var sprite = ghostView.sprite;
            var t = ghostView.transform;
            Vector2 size = Vector2.Scale(sprite.rect.size / sprite.pixelsPerUnit, t.lossyScale);
            Vector2 offset = Vector2.Scale((sprite.rect.size * .5f - sprite.pivot) / sprite.pixelsPerUnit, t.lossyScale);
            if (ghostView.flipX) offset.x = -offset.x;
            Vector2 centre = (Vector2)t.position + offset;
            Vector3 min = cam.WorldToScreenPoint(centre - size / 2), max = cam.WorldToScreenPoint(centre + size / 2);
            var rect = new Rect(min.x / scale, (Screen.height - max.y) / scale, (max.x - min.x) / scale, (max.y - min.y) / scale);
            var tex = sprite.texture;
            var uv = new Rect(sprite.rect.x / tex.width, sprite.rect.y / tex.height,
                sprite.rect.width / tex.width, sprite.rect.height / tex.height);
            if (ghostView.flipX) uv = new Rect(uv.x + uv.width, uv.y, -uv.width, uv.height);
            GUI.DrawTextureWithTexCoords(rect, tex, uv);

            int shown = Mathf.Min(descentLine.Length, (int)ghostChars);
            if (shown <= 0 || cineT > GhostLineAt + GhostLineHold + .4f) return;
            CardStyles();
            cardTitle.fontSize = 17;
            var bubble = new Rect(rect.center.x - 110, rect.y - 50, 220, 40);
            bubble.x = Mathf.Clamp(bubble.x, 8, w - bubble.width - 8);
            Round(Grow(bubble, 3), Ink, 17);
            Round(bubble, Paper, 14);
            Round(new Rect(rect.center.x - 5, bubble.yMax - 2, 10, 10), Paper, 5);
            cardTitle.alignment = TextAnchor.MiddleCenter;
            cardTitle.normal.textColor = Ink;
            GUI.Label(bubble, descentLine.Substring(0, shown), cardTitle);
            cardTitle.alignment = TextAnchor.MiddleLeft;
            cardTitle.fontSize = 24;
        }

        // The night as a timer in the middle of the top bar: clock face, time, progress to midnight.
        GUIStyle clockNote;
        void DrawClock(float w)
        {
            if (clockIn <= 0) return;
            CardStyles();
            clockNote ??= new GUIStyle(label) { font = RoundFont, fontSize = 11, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            float y = Mathf.LerpUnclamped(-40, 5, EaseOutBack(clockIn));
            var pill = new Rect(w / 2 - 105, y, 210, 33);
            Round(Grow(pill, 2), Ink, 19);
            Round(pill, Plum, 17);
            int left = PartyState.Midnight - Now;
            bool late = left <= 30 && !State.Ended;
            Color accent = late ? Peach : Gold;
            var face = new Rect(pill.x + 6, pill.y + 5, 23, 23);
            Round(face, accent, 12);
            Fill(new Rect(face.x + 10.5f, face.y + 5, 2, 8), Ink);
            Fill(new Rect(face.x + 10.5f, face.y + 11, 6, 2), Ink);
            cardTitle.fontSize = 20;
            cardTitle.normal.textColor = accent;
            GUI.Label(new Rect(pill.x + 35, pill.y, 62, 33), State.Clock, cardTitle);
            cardTitle.fontSize = 24;
            var bar = new Rect(pill.x + 98, pill.y + 8, 100, 6);
            Round(bar, new Color(0, 0, 0, .45f), 3);
            float done = Mathf.Clamp01((float)((TimeInMinutes - PartyState.Start) / (PartyState.Midnight - PartyState.Start)));
            if (done > .03f) Round(new Rect(bar.x, bar.y, bar.width * done, bar.height), late ? Peach : Amber, 3);
            clockNote.normal.textColor = new Color32(214, 198, 210, 255);
            GUI.Label(new Rect(bar.x, pill.y + 15, 104, 15), $"{Loop}회차   자정까지 {left}분", clockNote);
            if (clockIn >= 1 && !InCinematic) DrawSpeed(pill);
        }

        static readonly string[] SpeedNames = { "II", "0.5", "1", "1.5" };
        static readonly float[] SpeedValues = { 0, .5f, 1f, 1.5f };

        // Four round buttons right of the clock. Keys: P holds, 1 2 3 pick a speed.
        void DrawSpeed(Rect pill)
        {
            chunkyText ??= new GUIStyle(label) { font = RoundFont, fontStyle = FontStyle.Normal, wordWrap = false };
            chunkyText.fontSize = 12;
            for (int i = 0; i < SpeedNames.Length; i++)
            {
                var r = new Rect(pill.xMax + 10 + i * 33, pill.y + 3, 29, 27);
                bool chosen = i == 0 ? held : !held && Mathf.Approximately(speed, SpeedValues[i]);
                Round(Grow(r, 2), Ink, 15);
                Round(r, chosen ? Amber : Plum, 13);
                chunkyText.normal.textColor = chosen ? Ink : new Color32(214, 198, 210, 255);
                GUI.Label(r, SpeedNames[i], chunkyText);
                if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) continue;
                Sfx("ui_click");
                if (i == 0) held = !held;
                else SetSpeed(SpeedValues[i]);
            }
        }

        void SetSpeed(float value)
        {
            held = false;
            speed = value;
        }

        void SpeedKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || InCinematic || clockHeld || popup != 0 || menuOpen || notebook || boardOpen) return;
            if (kb.pKey.wasPressedThisFrame) held = !held;
            else if (kb.digit1Key.wasPressedThisFrame) SetSpeed(SpeedValues[1]);
            else if (kb.digit2Key.wasPressedThisFrame) SetSpeed(SpeedValues[2]);
            else if (kb.digit3Key.wasPressedThisFrame) SetSpeed(SpeedValues[3]);
        }
    }
}
